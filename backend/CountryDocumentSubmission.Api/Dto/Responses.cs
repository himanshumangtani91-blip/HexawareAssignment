using CountryDocumentSubmission.Api.Enums;

namespace CountryDocumentSubmission.Api.Dto;

public sealed record CountryDto(string Code, string Name);

public sealed record UserRoleDto(string CountryCode, CountryRole Role);

public sealed record UserProfileDto(
    string Id,
    string DisplayName,
    string Email,
    IReadOnlyList<UserRoleDto> Roles);

public sealed record ReviewerDto(string Id, string DisplayName, string Email, string CountryCode);

public sealed record RecipientDto(string Id, string CountryCode, string Name, string Department);

public sealed record WorkingDocumentDto(
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256Hash,
    string UploadedByUserId,
    DateTimeOffset UploadedAtUtc);

public sealed record DocumentSnapshotDto(
    int Id,
    int VersionNumber,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256Hash,
    string SubmittedByUserId,
    string SubmittedByDisplayName,
    DateTimeOffset SubmittedAtUtc,
    string? SubmissionNotes,
    string AssignedReviewerId,
    string AssignedReviewerDisplayName,
    DecisionOutcome Outcome,
    string? ReviewedByUserId,
    string? ReviewedByDisplayName,
    DateTimeOffset? ReviewedAtUtc,
    string? ReviewComments);

public sealed record WorkflowStepDto(
    int Id,
    int StepOrder,
    WorkflowStepType StepType,
    string Status,
    string? AssignedReviewerId,
    string? AssignedReviewerDisplayName,
    int? CurrentSnapshotId,
    int? CurrentSnapshotVersion,
    int? ApprovedSnapshotId,
    int? ApprovedSnapshotVersion,
    string? RecipientId,
    string? RecipientName,
    string? CompletedByUserId,
    string? CompletedByDisplayName,
    DateTimeOffset? CompletedAtUtc,
    string? Notes);

public sealed record SubmissionSummaryDto(
    int Id,
    string CountryCode,
    string CountryName,
    string Title,
    SubmissionStatus Status,
    string CreatedByUserId,
    string CreatedByDisplayName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    int SnapshotCount,
    int? ApprovedSnapshotVersion);

public sealed record SubmissionDetailDto(
    int Id,
    string CountryCode,
    string CountryName,
    string Title,
    string? Description,
    SubmissionStatus Status,
    string CreatedByUserId,
    string CreatedByDisplayName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    WorkingDocumentDto? WorkingDocument,
    IReadOnlyList<WorkflowStepDto> Steps,
    IReadOnlyList<DocumentSnapshotDto> Snapshots);

public sealed record AuditEntryDto(
    int Id,
    int SubmissionId,
    AuditEventType EventType,
    string ActorUserId,
    string ActorDisplayName,
    CountryRole ActorRole,
    WorkflowStepType? StepType,
    int? SnapshotVersion,
    string? TargetUserId,
    string? RecipientId,
    string? Details,
    DateTimeOffset OccurredAtUtc);

public sealed record DocumentDownloadResult(
    Stream Content,
    string ContentType,
    string FileName);
