using CountryDocumentSubmission.Api.Constants;
using CountryDocumentSubmission.Api.Data.Scaffolded;
using CountryDocumentSubmission.Api.Data.Scaffolded.Entities;
using CountryDocumentSubmission.Api.Dto;
using CountryDocumentSubmission.Api.Enums;
using CountryDocumentSubmission.Api.Exceptions;
using CountryDocumentSubmission.Api.Security;
using CountryDocumentSubmission.Api.Storage;
using Microsoft.EntityFrameworkCore;

namespace CountryDocumentSubmission.Api.Services;

public sealed class SubmissionService(
    AppDbContext dbContext,
    ICurrentUser currentUser,
    IDocumentStorage documentStorage,
    TimeProvider timeProvider) : ISubmissionService
{
    public async Task<SubmissionDetailDto> CreateAsync(
        CreateSubmissionRequest request,
        CancellationToken cancellationToken = default)
    {
        var countryCode = request.CountryCode.Trim().ToUpperInvariant();

        var country = await dbContext.Countries
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Code == countryCode, cancellationToken);

        if (country is null)
        {
            throw new ValidationException(ErrorMessages.CountryNotFound(countryCode), ErrorCodes.InvalidCountry);
        }

        EnsureCountryRole(countryCode, CountryRole.CountryEditor,
            ErrorMessages.OnlyEditorsMayCreate(countryCode));

        var now = timeProvider.GetUtcNow();

        var submission = new Submission
        {
            CountryId = country.CountryId,
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Status = (int)SubmissionStatus.Draft,
            CreatedByUserId = currentUser.UserDbId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            ConcurrencyStamp = 1
        };

        // Fixed two-step workflow enforced by SQL CHECK and UNIQUE constraints.
        submission.WorkflowSteps.Add(new WorkflowStep
        {
            StepOrder = 1,
            StepType = (int)WorkflowStepType.CountryDecision
        });

        submission.WorkflowSteps.Add(new WorkflowStep
        {
            StepOrder = 2,
            StepType = (int)WorkflowStepType.CountryDistribution
        });

        submission.AuditEntries.Add(CreateAuditEntry(
            AuditEventType.SubmissionCreated,
            CountryRole.CountryEditor,
            now,
            details: $"Created submission '{submission.Title}' for {country.Name} ({country.Code})."));

        dbContext.Submissions.Add(submission);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await LoadDetailDtoAsync(submission.SubmissionId, cancellationToken);
    }

    public async Task<IReadOnlyList<SubmissionSummaryDto>> ListAsync(
        string? countryCode,
        SubmissionStatus? status,
        CancellationToken cancellationToken = default)
    {
        var accessibleCountries = currentUser.GetAccessibleCountries();
        if (accessibleCountries.Count == 0)
        {
            return [];
        }

        var query = dbContext.Submissions
            .AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.Country)
            .Include(s => s.CreatedByUser)
            .Include(s => s.WorkflowSteps)
                .ThenInclude(st => st.ApprovedSnapshot)
            .Include(s => s.DocumentSnapshots)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            var normalizedCode = countryCode.Trim().ToUpperInvariant();
            if (!accessibleCountries.Contains(normalizedCode))
            {
                throw new ForbiddenException(
                    ErrorMessages.CountryListAccessDenied(normalizedCode),
                    ErrorCodes.CountryAccessDenied);
            }

            query = query.Where(s => s.Country.Code == normalizedCode);
        }
        else
        {
            query = query.Where(s => accessibleCountries.Contains(s.Country.Code));
        }

        if (status.HasValue)
        {
            var statusCode = (int)status.Value;
            query = query.Where(s => s.Status == statusCode);
        }

        var submissions = await query
            .OrderByDescending(s => s.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

        return submissions
            .Select(s =>
            {
                var decisionStep = s.WorkflowSteps.FirstOrDefault(
                    st => st.StepType == (int)WorkflowStepType.CountryDecision);
                var submittedCount = s.DocumentSnapshots.Count(sn => sn.Outcome != (int)DecisionOutcome.Draft);

                return new SubmissionSummaryDto(
                    s.SubmissionId,
                    s.Country.Code,
                    s.Country.Name,
                    s.Title,
                    (SubmissionStatus)s.Status,
                    s.CreatedByUser.UserKey,
                    s.CreatedByUser.DisplayName,
                    s.CreatedAtUtc,
                    s.UpdatedAtUtc,
                    submittedCount,
                    decisionStep?.ApprovedSnapshot?.VersionNumber);
            })
            .ToList();
    }

    public async Task<SubmissionDetailDto> GetByIdAsync(
        int submissionId,
        CancellationToken cancellationToken = default)
    {
        var submission = await LoadTrackedSubmissionOrThrowAsync(submissionId, asNoTracking: true, cancellationToken);
        EnsureCountryAccess(submission.Country.Code);
        return MapToDetailDto(submission);
    }

    public async Task<SubmissionDetailDto> UploadWorkingDocumentAsync(
        int submissionId,
        string fileName,
        string contentType,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var submission = await LoadTrackedSubmissionOrThrowAsync(submissionId, asNoTracking: false, cancellationToken);

        EnsureCountryRole(submission.Country.Code, CountryRole.CountryEditor,
            ErrorMessages.OnlyEditorsMayUpload(submission.Country.Code));

        var currentStatus = (SubmissionStatus)submission.Status;
        if (currentStatus is not (SubmissionStatus.Draft or SubmissionStatus.ReturnedForRevision))
        {
            throw new ConflictException(
                ErrorMessages.DocumentLocked(currentStatus),
                ErrorCodes.DocumentLocked);
        }

        var safeFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            throw new ValidationException(ErrorMessages.FileNameRequired, ErrorCodes.InvalidFileName);
        }

        var normalizedContentType = string.IsNullOrWhiteSpace(contentType)
            ? "application/octet-stream"
            : contentType.Trim();

        var stored = await documentStorage.SaveDraftAsync(submissionId, safeFileName, content, cancellationToken);
        var now = timeProvider.GetUtcNow();

        var existingDraft = submission.DocumentSnapshots
            .FirstOrDefault(s => s.Outcome == (int)DecisionOutcome.Draft);

        if (existingDraft is null)
        {
            var draftSnapshot = new DocumentSnapshot
            {
                SubmissionId = submission.SubmissionId,
                VersionNumber = null,
                FileName = safeFileName,
                ContentType = normalizedContentType,
                SizeBytes = checked((int)stored.SizeBytes),
                Sha256Hash = stored.Sha256Hash,
                StorageKey = stored.StorageKey,
                SubmittedByUserId = currentUser.UserDbId,
                SubmittedAtUtc = now,
                AssignedReviewerId = null,
                Outcome = (int)DecisionOutcome.Draft
            };
            dbContext.DocumentSnapshots.Add(draftSnapshot);
        }
        else
        {
            existingDraft.FileName = safeFileName;
            existingDraft.ContentType = normalizedContentType;
            existingDraft.SizeBytes = checked((int)stored.SizeBytes);
            existingDraft.Sha256Hash = stored.Sha256Hash;
            existingDraft.StorageKey = stored.StorageKey;
            existingDraft.SubmittedByUserId = currentUser.UserDbId;
            existingDraft.SubmittedAtUtc = now;
        }

        Touch(submission, now);
        submission.AuditEntries.Add(CreateAuditEntry(
            AuditEventType.DocumentUploaded,
            CountryRole.CountryEditor,
            now,
            stepType: WorkflowStepType.CountryDecision,
            details: $"Uploaded working document '{safeFileName}' ({stored.SizeBytes} bytes, sha256:{stored.Sha256Hash[..12]})."));

        await dbContext.SaveChangesAsync(cancellationToken);

        return await LoadDetailDtoAsync(submission.SubmissionId, cancellationToken);
    }

    public async Task<SubmissionDetailDto> SubmitDecisionAsync(
        int submissionId,
        SubmitDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        var submission = await LoadTrackedSubmissionOrThrowAsync(submissionId, asNoTracking: false, cancellationToken);

        EnsureCountryRole(submission.Country.Code, CountryRole.CountryEditor,
            ErrorMessages.OnlyEditorsMaySubmitDecision(submission.Country.Code));

        var currentStatus = (SubmissionStatus)submission.Status;
        if (currentStatus is not (SubmissionStatus.Draft or SubmissionStatus.ReturnedForRevision))
        {
            throw new ConflictException(
                ErrorMessages.CannotSubmitInStatus(currentStatus),
                ErrorCodes.InvalidWorkflowTransition);
        }

        var draftDoc = submission.DocumentSnapshots
            .FirstOrDefault(s => s.Outcome == (int)DecisionOutcome.Draft);

        var submittedSnapshots = submission.DocumentSnapshots
            .Where(s => s.Outcome != (int)DecisionOutcome.Draft && s.VersionNumber.HasValue)
            .ToList();

        var sourceDoc = draftDoc
            ?? submittedSnapshots.OrderByDescending(s => s.VersionNumber).FirstOrDefault();

        if (sourceDoc is null)
        {
            throw new ValidationException(
                ErrorMessages.DocumentRequiredForDecision,
                ErrorCodes.DocumentRequired);
        }

        var reviewerKey = request.ReviewerId.Trim();
        if (string.Equals(reviewerKey, currentUser.UserId, StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException(
                ErrorMessages.SelfReviewNotAllowed,
                ErrorCodes.SelfReviewNotAllowed);
        }

        const int reviewerRoleId = (int)CountryRole.CountryReviewer;
        var reviewer = await dbContext.UserCountryRoles
            .AsNoTracking()
            .Where(r => r.User.UserKey == reviewerKey
                        && r.CountryId == submission.CountryId
                        && r.RoleId == reviewerRoleId
                        && r.User.IsActive)
            .Select(r => new { r.User.UserId, r.User.UserKey })
            .FirstOrDefaultAsync(cancellationToken);

        if (reviewer is null)
        {
            throw new ValidationException(
                ErrorMessages.IneligibleReviewer(reviewerKey, submission.Country.Code),
                ErrorCodes.IneligibleReviewer);
        }

        var nextVersion = submittedSnapshots.Count == 0
            ? 1
            : submittedSnapshots.Max(s => s.VersionNumber!.Value) + 1;

        var frozen = await documentStorage.FreezeSnapshotAsync(
            submissionId,
            nextVersion,
            sourceDoc.StorageKey,
            sourceDoc.FileName,
            cancellationToken);

        var now = timeProvider.GetUtcNow();
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        DocumentSnapshot snapshot;
        if (draftDoc is not null)
        {
            // Promote the active draft row into an immutable submitted snapshot.
            draftDoc.VersionNumber = nextVersion;
            draftDoc.SizeBytes = checked((int)frozen.SizeBytes);
            draftDoc.Sha256Hash = frozen.Sha256Hash;
            draftDoc.StorageKey = frozen.StorageKey;
            draftDoc.SubmittedByUserId = currentUser.UserDbId;
            draftDoc.SubmittedAtUtc = now;
            draftDoc.SubmissionNotes = notes;
            draftDoc.AssignedReviewerId = reviewer.UserId;
            draftDoc.Outcome = (int)DecisionOutcome.Pending;
            snapshot = draftDoc;
        }
        else
        {
            // Resubmitting without uploading a new draft: append a fresh immutable snapshot so earlier versions remain untouched.
            snapshot = new DocumentSnapshot
            {
                SubmissionId = submission.SubmissionId,
                VersionNumber = nextVersion,
                FileName = sourceDoc.FileName,
                ContentType = sourceDoc.ContentType,
                SizeBytes = checked((int)frozen.SizeBytes),
                Sha256Hash = frozen.Sha256Hash,
                StorageKey = frozen.StorageKey,
                SubmittedByUserId = currentUser.UserDbId,
                SubmittedAtUtc = now,
                SubmissionNotes = notes,
                AssignedReviewerId = reviewer.UserId,
                Outcome = (int)DecisionOutcome.Pending
            };
            dbContext.DocumentSnapshots.Add(snapshot);
        }

        var decisionStep = GetStep(submission, WorkflowStepType.CountryDecision);
        decisionStep.AssignedReviewerId = reviewer.UserId;
        decisionStep.CurrentSnapshot = snapshot;
        decisionStep.Notes = notes;

        submission.Status = (int)SubmissionStatus.InReview;
        Touch(submission, now);

        submission.AuditEntries.Add(CreateAuditEntry(
            nextVersion == 1 ? AuditEventType.DecisionSubmitted : AuditEventType.DecisionResubmitted,
            CountryRole.CountryEditor,
            now,
            stepType: WorkflowStepType.CountryDecision,
            snapshotVersion: nextVersion,
            targetUserDbId: reviewer.UserId,
            details: notes ?? $"Submitted snapshot v{nextVersion} ('{snapshot.FileName}') for review."));

        await dbContext.SaveChangesAsync(cancellationToken);

        return await LoadDetailDtoAsync(submission.SubmissionId, cancellationToken);
    }

    public async Task<SubmissionDetailDto> ApproveDecisionAsync(
        int submissionId,
        ApproveDecisionRequest? request,
        CancellationToken cancellationToken = default)
    {
        var submission = await LoadTrackedSubmissionOrThrowAsync(submissionId, asNoTracking: false, cancellationToken);

        EnsureCountryRole(submission.Country.Code, CountryRole.CountryReviewer,
            ErrorMessages.OnlyReviewersMayApprove(submission.Country.Code));

        var decisionStep = GetStep(submission, WorkflowStepType.CountryDecision);

        if (decisionStep.AssignedReviewerId.HasValue && decisionStep.AssignedReviewerId.Value != currentUser.UserDbId)
        {
            throw new ForbiddenException(
                ErrorMessages.OnlyAssignedReviewerMayApprove,
                ErrorCodes.NotAssignedReviewer);
        }

        if (submission.Status != (int)SubmissionStatus.InReview)
        {
            throw new ConflictException(
                ErrorMessages.CannotApproveInStatus((SubmissionStatus)submission.Status),
                ErrorCodes.InvalidWorkflowTransition);
        }

        if (decisionStep.AssignedReviewerId != currentUser.UserDbId)
        {
            throw new ForbiddenException(
                ErrorMessages.OnlyAssignedReviewerMayApprove,
                ErrorCodes.NotAssignedReviewer);
        }

        var activeSnapshot = submission.DocumentSnapshots
            .FirstOrDefault(s => s.DocumentSnapshotId == decisionStep.CurrentSnapshotId)
            ?? throw new ConflictException(ErrorMessages.SnapshotMissing, ErrorCodes.SnapshotMissing);

        if (activeSnapshot.Outcome != (int)DecisionOutcome.Pending)
        {
            throw new ConflictException(ErrorMessages.SnapshotAlreadyReviewed, ErrorCodes.SnapshotAlreadyReviewed);
        }

        var now = timeProvider.GetUtcNow();
        var comments = string.IsNullOrWhiteSpace(request?.Comments) ? null : request.Comments.Trim();

        activeSnapshot.Outcome = (int)DecisionOutcome.Approved;
        activeSnapshot.ReviewedByUserId = currentUser.UserDbId;
        activeSnapshot.ReviewedAtUtc = now;
        activeSnapshot.ReviewComments = comments;

        decisionStep.ApprovedSnapshotId = activeSnapshot.DocumentSnapshotId;
        decisionStep.CompletedByUserId = currentUser.UserDbId;
        decisionStep.CompletedAtUtc = now;
        decisionStep.Notes = comments;

        submission.Status = (int)SubmissionStatus.Approved;
        Touch(submission, now);

        submission.AuditEntries.Add(CreateAuditEntry(
            AuditEventType.DecisionApproved,
            CountryRole.CountryReviewer,
            now,
            stepType: WorkflowStepType.CountryDecision,
            snapshotVersion: activeSnapshot.VersionNumber,
            details: comments ?? $"Approved snapshot v{activeSnapshot.VersionNumber}."));

        await dbContext.SaveChangesAsync(cancellationToken);

        return await LoadDetailDtoAsync(submission.SubmissionId, cancellationToken);
    }

    public async Task<SubmissionDetailDto> ReturnDecisionAsync(
        int submissionId,
        ReturnDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        var submission = await LoadTrackedSubmissionOrThrowAsync(submissionId, asNoTracking: false, cancellationToken);

        EnsureCountryRole(submission.Country.Code, CountryRole.CountryReviewer,
            ErrorMessages.OnlyReviewersMayReturn(submission.Country.Code));

        var decisionStep = GetStep(submission, WorkflowStepType.CountryDecision);

        if (decisionStep.AssignedReviewerId.HasValue && decisionStep.AssignedReviewerId.Value != currentUser.UserDbId)
        {
            throw new ForbiddenException(
                ErrorMessages.OnlyAssignedReviewerMayReturn,
                ErrorCodes.NotAssignedReviewer);
        }

        if (submission.Status != (int)SubmissionStatus.InReview)
        {
            throw new ConflictException(
                ErrorMessages.CannotReturnInStatus((SubmissionStatus)submission.Status),
                ErrorCodes.InvalidWorkflowTransition);
        }

        if (decisionStep.AssignedReviewerId != currentUser.UserDbId)
        {
            throw new ForbiddenException(
                ErrorMessages.OnlyAssignedReviewerMayReturn,
                ErrorCodes.NotAssignedReviewer);
        }

        if (string.IsNullOrWhiteSpace(request.Comments))
        {
            throw new ValidationException(ErrorMessages.CommentsRequired, ErrorCodes.CommentsRequired);
        }

        var activeSnapshot = submission.DocumentSnapshots
            .FirstOrDefault(s => s.DocumentSnapshotId == decisionStep.CurrentSnapshotId)
            ?? throw new ConflictException(ErrorMessages.SnapshotMissing, ErrorCodes.SnapshotMissing);

        if (activeSnapshot.Outcome != (int)DecisionOutcome.Pending)
        {
            throw new ConflictException(ErrorMessages.SnapshotAlreadyReviewed, ErrorCodes.SnapshotAlreadyReviewed);
        }

        var now = timeProvider.GetUtcNow();
        var comments = request.Comments.Trim();

        activeSnapshot.Outcome = (int)DecisionOutcome.Returned;
        activeSnapshot.ReviewedByUserId = currentUser.UserDbId;
        activeSnapshot.ReviewedAtUtc = now;
        activeSnapshot.ReviewComments = comments;

        decisionStep.Notes = comments;

        submission.Status = (int)SubmissionStatus.ReturnedForRevision;
        Touch(submission, now);

        submission.AuditEntries.Add(CreateAuditEntry(
            AuditEventType.DecisionReturned,
            CountryRole.CountryReviewer,
            now,
            stepType: WorkflowStepType.CountryDecision,
            snapshotVersion: activeSnapshot.VersionNumber,
            details: comments));

        await dbContext.SaveChangesAsync(cancellationToken);

        return await LoadDetailDtoAsync(submission.SubmissionId, cancellationToken);
    }

    public async Task<SubmissionDetailDto> CompleteDistributionAsync(
        int submissionId,
        CompleteDistributionRequest request,
        CancellationToken cancellationToken = default)
    {
        var submission = await LoadTrackedSubmissionOrThrowAsync(submissionId, asNoTracking: false, cancellationToken);

        EnsureCountryRole(submission.Country.Code, CountryRole.CountryEditor,
            ErrorMessages.OnlyEditorsMayDistribute(submission.Country.Code));

        var decisionStep = GetStep(submission, WorkflowStepType.CountryDecision);
        var distributionStep = GetStep(submission, WorkflowStepType.CountryDistribution);

        if (submission.Status == (int)SubmissionStatus.Completed)
        {
            throw new ConflictException(ErrorMessages.DistributionAlreadyCompleted, ErrorCodes.AlreadyCompleted);
        }

        if (submission.Status != (int)SubmissionStatus.Approved ||
            !decisionStep.ApprovedSnapshotId.HasValue)
        {
            throw new ConflictException(
                ErrorMessages.DecisionNotApproved,
                ErrorCodes.NotApproved);
        }

        var recipientKey = request.RecipientId.Trim();
        var recipient = await dbContext.DistributionRecipients
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.RecipientKey == recipientKey && r.CountryId == submission.CountryId && r.IsActive,
                cancellationToken);

        if (recipient is null)
        {
            throw new ValidationException(
                ErrorMessages.IneligibleRecipient(recipientKey, submission.Country.Code),
                ErrorCodes.IneligibleRecipient);
        }

        var approvedSnapshot = submission.DocumentSnapshots.Single(
            s => s.DocumentSnapshotId == decisionStep.ApprovedSnapshotId.Value);

        var now = timeProvider.GetUtcNow();
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        distributionStep.RecipientId = recipient.RecipientId;
        distributionStep.ApprovedSnapshotId = approvedSnapshot.DocumentSnapshotId;
        distributionStep.CompletedByUserId = currentUser.UserDbId;
        distributionStep.CompletedAtUtc = now;
        distributionStep.Notes = notes;

        submission.Status = (int)SubmissionStatus.Completed;
        Touch(submission, now);

        submission.AuditEntries.Add(CreateAuditEntry(
            AuditEventType.DistributionCompleted,
            CountryRole.CountryEditor,
            now,
            stepType: WorkflowStepType.CountryDistribution,
            snapshotVersion: approvedSnapshot.VersionNumber,
            recipientDbId: recipient.RecipientId,
            details: notes ?? $"Recorded distribution of approved snapshot v{approvedSnapshot.VersionNumber} to '{recipient.Name}'."));

        await dbContext.SaveChangesAsync(cancellationToken);

        return await LoadDetailDtoAsync(submission.SubmissionId, cancellationToken);
    }

    public async Task<IReadOnlyList<DocumentSnapshotDto>> GetSnapshotsAsync(
        int submissionId,
        CancellationToken cancellationToken = default)
    {
        var submission = await LoadTrackedSubmissionOrThrowAsync(submissionId, asNoTracking: true, cancellationToken);
        EnsureCountryAccess(submission.Country.Code);
        return MapSnapshots(submission.DocumentSnapshots);
    }

    public async Task<DocumentDownloadResult> DownloadSnapshotAsync(
        int submissionId,
        int versionNumber,
        CancellationToken cancellationToken = default)
    {
        var submission = await dbContext.Submissions
            .AsNoTracking()
            .Include(s => s.Country)
            .Include(s => s.DocumentSnapshots)
            .FirstOrDefaultAsync(s => s.SubmissionId == submissionId, cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.SubmissionNotFound(submissionId));

        EnsureCountryAccess(submission.Country.Code);

        var snapshot = submission.DocumentSnapshots
            .FirstOrDefault(s => s.Outcome != (int)DecisionOutcome.Draft && s.VersionNumber == versionNumber)
            ?? throw new NotFoundException(ErrorMessages.SnapshotNotFound(submissionId, versionNumber));

        var stream = await documentStorage.OpenReadAsync(snapshot.StorageKey, cancellationToken);
        return new DocumentDownloadResult(stream, snapshot.ContentType, snapshot.FileName);
    }

    public async Task<DocumentDownloadResult> DownloadApprovedDocumentAsync(
        int submissionId,
        CancellationToken cancellationToken = default)
    {
        var submission = await dbContext.Submissions
            .AsNoTracking()
            .Include(s => s.Country)
            .Include(s => s.WorkflowSteps)
                .ThenInclude(st => st.ApprovedSnapshot)
            .FirstOrDefaultAsync(s => s.SubmissionId == submissionId, cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.SubmissionNotFound(submissionId));

        EnsureCountryAccess(submission.Country.Code);

        var approvedSnapshot = GetStep(submission, WorkflowStepType.CountryDecision).ApprovedSnapshot
            ?? throw new ConflictException(ErrorMessages.NoApprovedDocument, ErrorCodes.NotApproved);

        var stream = await documentStorage.OpenReadAsync(approvedSnapshot.StorageKey, cancellationToken);
        return new DocumentDownloadResult(stream, approvedSnapshot.ContentType, approvedSnapshot.FileName);
    }

    public async Task<IReadOnlyList<AuditEntryDto>> GetAuditTrailAsync(
        int submissionId,
        CancellationToken cancellationToken = default)
    {
        var submission = await dbContext.Submissions
            .AsNoTracking()
            .Select(s => new { s.SubmissionId, CountryCode = s.Country.Code })
            .FirstOrDefaultAsync(s => s.SubmissionId == submissionId, cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.SubmissionNotFound(submissionId));

        EnsureCountryAccess(submission.CountryCode);

        var entries = await dbContext.AuditEntries
            .AsNoTracking()
            .Include(a => a.ActorUser)
            .Include(a => a.TargetUser)
            .Include(a => a.Recipient)
            .Where(a => a.SubmissionId == submission.SubmissionId)
            .OrderBy(a => a.AuditEntryId)
            .ToListAsync(cancellationToken);

        return entries
            .Select(a => new AuditEntryDto(
                a.AuditEntryId,
                a.SubmissionId,
                (AuditEventType)a.EventType,
                a.ActorUser.UserKey,
                a.ActorDisplayName,
                (CountryRole)a.ActorRoleId,
                a.StepType.HasValue ? (WorkflowStepType)a.StepType.Value : null,
                a.SnapshotVersion,
                a.TargetUser?.UserKey,
                a.Recipient?.RecipientKey,
                a.Details,
                a.OccurredAtUtc))
            .ToList();
    }

    private void EnsureCountryRole(string countryCode, CountryRole requiredRole, string message)
    {
        if (!currentUser.HasRole(countryCode, requiredRole))
        {
            throw new ForbiddenException(message, ErrorCodes.InsufficientCountryRole);
        }
    }

    private void EnsureCountryAccess(string countryCode)
    {
        if (!currentUser.HasAnyAccessToCountry(countryCode))
        {
            throw new ForbiddenException(
                ErrorMessages.CountryAccessDenied(countryCode),
                ErrorCodes.CountryAccessDenied);
        }
    }

    private AuditEntry CreateAuditEntry(
        AuditEventType eventType,
        CountryRole actorRole,
        DateTimeOffset occurredAtUtc,
        WorkflowStepType? stepType = null,
        int? snapshotVersion = null,
        int? targetUserDbId = null,
        int? recipientDbId = null,
        string? details = null) =>
        new()
        {
            EventType = (int)eventType,
            ActorUserId = currentUser.UserDbId,
            ActorDisplayName = currentUser.DisplayName,
            ActorRoleId = (int)actorRole,
            StepType = stepType.HasValue ? (int)stepType.Value : null,
            SnapshotVersion = snapshotVersion,
            TargetUserId = targetUserDbId,
            RecipientId = recipientDbId,
            Details = details,
            OccurredAtUtc = occurredAtUtc
        };

    private static void Touch(Submission submission, DateTimeOffset now)
    {
        submission.UpdatedAtUtc = now;
        submission.ConcurrencyStamp++;
    }

    private static WorkflowStep GetStep(Submission submission, WorkflowStepType stepType) =>
        submission.WorkflowSteps.Single(s => s.StepType == (int)stepType);

    private async Task<Submission> LoadTrackedSubmissionOrThrowAsync(
        int submissionId,
        bool asNoTracking,
        CancellationToken cancellationToken)
    {
        IQueryable<Submission> query = dbContext.Submissions;
        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        query = query
            .AsSplitQuery()
            .Include(s => s.Country)
            .Include(s => s.CreatedByUser)
            .Include(s => s.WorkflowSteps)
                .ThenInclude(st => st.AssignedReviewer)
            .Include(s => s.WorkflowSteps)
                .ThenInclude(st => st.CurrentSnapshot)
            .Include(s => s.WorkflowSteps)
                .ThenInclude(st => st.ApprovedSnapshot)
            .Include(s => s.WorkflowSteps)
                .ThenInclude(st => st.Recipient)
            .Include(s => s.WorkflowSteps)
                .ThenInclude(st => st.CompletedByUser)
            .Include(s => s.DocumentSnapshots)
                .ThenInclude(sn => sn.SubmittedByUser)
            .Include(s => s.DocumentSnapshots)
                .ThenInclude(sn => sn.AssignedReviewer)
            .Include(s => s.DocumentSnapshots)
                .ThenInclude(sn => sn.ReviewedByUser);

        return await query.FirstOrDefaultAsync(s => s.SubmissionId == submissionId, cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.SubmissionNotFound(submissionId));
    }

    private async Task<SubmissionDetailDto> LoadDetailDtoAsync(int submissionId, CancellationToken cancellationToken)
    {
        var submission = await LoadTrackedSubmissionOrThrowAsync(submissionId, asNoTracking: true, cancellationToken);
        return MapToDetailDto(submission);
    }

    private static SubmissionDetailDto MapToDetailDto(Submission submission)
    {
        var workingSource = submission.DocumentSnapshots
            .FirstOrDefault(s => s.Outcome == (int)DecisionOutcome.Draft)
            ?? submission.DocumentSnapshots
                .Where(s => s.VersionNumber.HasValue)
                .OrderByDescending(s => s.VersionNumber)
                .FirstOrDefault();

        WorkingDocumentDto? workingDoc = workingSource is null
            ? null
            : new WorkingDocumentDto(
                workingSource.FileName,
                workingSource.ContentType,
                workingSource.SizeBytes,
                workingSource.Sha256Hash,
                workingSource.SubmittedByUser.UserKey,
                workingSource.SubmittedAtUtc);

        var submissionStatus = (SubmissionStatus)submission.Status;

        var steps = submission.WorkflowSteps
            .OrderBy(st => st.StepOrder)
            .Select(st =>
            {
                var stepType = (WorkflowStepType)st.StepType;
                return new WorkflowStepDto(
                    st.WorkflowStepId,
                    st.StepOrder,
                    stepType,
                    DeriveStepStatus(stepType, submissionStatus),
                    st.AssignedReviewer?.UserKey,
                    st.AssignedReviewer?.DisplayName,
                    st.CurrentSnapshotId,
                    st.CurrentSnapshot?.VersionNumber,
                    st.ApprovedSnapshotId,
                    st.ApprovedSnapshot?.VersionNumber,
                    st.Recipient?.RecipientKey,
                    st.Recipient?.Name,
                    st.CompletedByUser?.UserKey,
                    st.CompletedByUser?.DisplayName,
                    st.CompletedAtUtc,
                    st.Notes);
            })
            .ToList();

        return new SubmissionDetailDto(
            submission.SubmissionId,
            submission.Country.Code,
            submission.Country.Name,
            submission.Title,
            submission.Description,
            submissionStatus,
            submission.CreatedByUser.UserKey,
            submission.CreatedByUser.DisplayName,
            submission.CreatedAtUtc,
            submission.UpdatedAtUtc,
            workingDoc,
            steps,
            MapSnapshots(submission.DocumentSnapshots));
    }

    private static string DeriveStepStatus(WorkflowStepType stepType, SubmissionStatus submissionStatus) =>
        (stepType, submissionStatus) switch
        {
            (WorkflowStepType.CountryDecision, SubmissionStatus.Draft) => StepStatusNames.NotStarted,
            (WorkflowStepType.CountryDecision, SubmissionStatus.InReview) => StepStatusNames.InReview,
            (WorkflowStepType.CountryDecision, SubmissionStatus.ReturnedForRevision) => StepStatusNames.Returned,
            (WorkflowStepType.CountryDecision, SubmissionStatus.Approved or SubmissionStatus.Completed) => StepStatusNames.Approved,
            (WorkflowStepType.CountryDistribution, SubmissionStatus.Completed) => StepStatusNames.Completed,
            (WorkflowStepType.CountryDistribution, _) => StepStatusNames.NotStarted,
            _ => StepStatusNames.NotStarted
        };

    private static List<DocumentSnapshotDto> MapSnapshots(IEnumerable<DocumentSnapshot> snapshots) =>
        snapshots
            .Where(sn => sn.Outcome != (int)DecisionOutcome.Draft && sn.VersionNumber.HasValue)
            .OrderBy(sn => sn.VersionNumber!.Value)
            .Select(sn => new DocumentSnapshotDto(
                sn.DocumentSnapshotId,
                sn.VersionNumber!.Value,
                sn.FileName,
                sn.ContentType,
                sn.SizeBytes,
                sn.Sha256Hash,
                sn.SubmittedByUser.UserKey,
                sn.SubmittedByUser.DisplayName,
                sn.SubmittedAtUtc,
                sn.SubmissionNotes,
                sn.AssignedReviewer!.UserKey,
                sn.AssignedReviewer.DisplayName,
                (DecisionOutcome)sn.Outcome,
                sn.ReviewedByUser?.UserKey,
                sn.ReviewedByUser?.DisplayName,
                sn.ReviewedAtUtc,
                sn.ReviewComments))
            .ToList();
}
