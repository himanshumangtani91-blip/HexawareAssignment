using CountryDocumentSubmission.Api.Constants;
using CountryDocumentSubmission.Api.Dto;
using CountryDocumentSubmission.Api.Enums;
using CountryDocumentSubmission.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CountryDocumentSubmission.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/submissions")]
public sealed class SubmissionsController(ISubmissionService submissionService) : ControllerBase
{
    /// <summary>Creates a new submission with the fixed two-step workflow (Country Editor only).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(SubmissionDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SubmissionDetailDto>> Create(
        [FromBody] CreateSubmissionRequest request,
        CancellationToken cancellationToken)
    {
        var created = await submissionService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { submissionId = created.Id }, created);
    }

    /// <summary>Lists submissions scoped to the caller's authorized countries.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SubmissionSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<SubmissionSummaryDto>>> List(
        [FromQuery] string? countryCode,
        [FromQuery] SubmissionStatus? status,
        CancellationToken cancellationToken)
    {
        var submissions = await submissionService.ListAsync(countryCode, status, cancellationToken);
        return Ok(submissions);
    }

    /// <summary>Retrieves full submission details, workflow step states, and snapshot history.</summary>
    [HttpGet("{submissionId:int}")]
    [ProducesResponseType(typeof(SubmissionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubmissionDetailDto>> GetById(
        int submissionId,
        CancellationToken cancellationToken)
    {
        var submission = await submissionService.GetByIdAsync(submissionId, cancellationToken);
        return Ok(submission);
    }

    /// <summary>Uploads or replaces the working draft document (Country Editor only, Draft or ReturnedForRevision).</summary>
    [HttpPost("{submissionId:int}/document")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(SubmissionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SubmissionDetailDto>> UploadDocument(
        int submissionId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return UnprocessableEntity(new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = ErrorCodes.FileRequired,
                Detail = ErrorMessages.FileRequired
            });
        }

        await using var stream = file.OpenReadStream();
        var updated = await submissionService.UploadWorkingDocumentAsync(
            submissionId,
            file.FileName,
            file.ContentType,
            stream,
            cancellationToken);

        return Ok(updated);
    }

    /// <summary>
    /// Step 1 (Country Decision): Freezes the current working document into a new immutable snapshot,
    /// assigns an eligible Country Reviewer, and submits for review (Country Editor only).
    /// </summary>
    [HttpPost("{submissionId:int}/decision/submit")]
    [ProducesResponseType(typeof(SubmissionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SubmissionDetailDto>> SubmitDecision(
        int submissionId,
        [FromBody] SubmitDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await submissionService.SubmitDecisionAsync(submissionId, request, cancellationToken);
        return Ok(updated);
    }

    /// <summary>
    /// Step 1 (Country Decision): Approves the active snapshot and pins it on the decision step
    /// (assigned Country Reviewer authorized for the submission's country only).
    /// </summary>
    [HttpPost("{submissionId:int}/decision/approve")]
    [ProducesResponseType(typeof(SubmissionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SubmissionDetailDto>> ApproveDecision(
        int submissionId,
        [FromBody] ApproveDecisionRequest? request,
        CancellationToken cancellationToken)
    {
        var updated = await submissionService.ApproveDecisionAsync(submissionId, request, cancellationToken);
        return Ok(updated);
    }

    /// <summary>
    /// Step 1 (Country Decision): Returns the submission for revision while preserving the submitted snapshot in history
    /// (assigned Country Reviewer authorized for the submission's country only).
    /// </summary>
    [HttpPost("{submissionId:int}/decision/return")]
    [ProducesResponseType(typeof(SubmissionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SubmissionDetailDto>> ReturnDecision(
        int submissionId,
        [FromBody] ReturnDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await submissionService.ReturnDecisionAsync(submissionId, request, cancellationToken);
        return Ok(updated);
    }

    /// <summary>
    /// Step 2 (Country Distribution): Records distribution of the approved snapshot to a country recipient
    /// and completes the submission (Country Editor only, requires Step 1 Approved).
    /// </summary>
    [HttpPost("{submissionId:int}/distribution/complete")]
    [ProducesResponseType(typeof(SubmissionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SubmissionDetailDto>> CompleteDistribution(
        int submissionId,
        [FromBody] CompleteDistributionRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await submissionService.CompleteDistributionAsync(submissionId, request, cancellationToken);
        return Ok(updated);
    }

    /// <summary>Lists all immutable document snapshots captured across decision submissions.</summary>
    [HttpGet("{submissionId:int}/snapshots")]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentSnapshotDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DocumentSnapshotDto>>> GetSnapshots(
        int submissionId,
        CancellationToken cancellationToken)
    {
        var snapshots = await submissionService.GetSnapshotsAsync(submissionId, cancellationToken);
        return Ok(snapshots);
    }

    /// <summary>Downloads the immutable document bytes for a specific snapshot version.</summary>
    [HttpGet("{submissionId:int}/snapshots/{versionNumber:int}/download")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> DownloadSnapshot(
        int submissionId,
        int versionNumber,
        CancellationToken cancellationToken)
    {
        var file = await submissionService.DownloadSnapshotAsync(submissionId, versionNumber, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Downloads the approved document snapshot pinned on the Country Decision step.</summary>
    [HttpGet("{submissionId:int}/approved-document")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> DownloadApprovedDocument(
        int submissionId,
        CancellationToken cancellationToken)
    {
        var file = await submissionService.DownloadApprovedDocumentAsync(submissionId, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Retrieves the chronological audit trail of workflow actions for the submission.</summary>
    [HttpGet("{submissionId:int}/audit")]
    [ProducesResponseType(typeof(IReadOnlyList<AuditEntryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AuditEntryDto>>> GetAuditTrail(
        int submissionId,
        CancellationToken cancellationToken)
    {
        var auditTrail = await submissionService.GetAuditTrailAsync(submissionId, cancellationToken);
        return Ok(auditTrail);
    }
}
