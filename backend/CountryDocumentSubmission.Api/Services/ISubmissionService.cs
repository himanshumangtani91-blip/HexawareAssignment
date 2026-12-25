using CountryDocumentSubmission.Api.Dto;
using CountryDocumentSubmission.Api.Enums;

namespace CountryDocumentSubmission.Api.Services;

public interface ISubmissionService
{
    Task<SubmissionDetailDto> CreateAsync(CreateSubmissionRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SubmissionSummaryDto>> ListAsync(string? countryCode, SubmissionStatus? status, CancellationToken cancellationToken = default);
    Task<SubmissionDetailDto> GetByIdAsync(int submissionId, CancellationToken cancellationToken = default);
    Task<SubmissionDetailDto> UploadWorkingDocumentAsync(int submissionId, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default);
    Task<SubmissionDetailDto> SubmitDecisionAsync(int submissionId, SubmitDecisionRequest request, CancellationToken cancellationToken = default);
    Task<SubmissionDetailDto> ApproveDecisionAsync(int submissionId, ApproveDecisionRequest? request, CancellationToken cancellationToken = default);
    Task<SubmissionDetailDto> ReturnDecisionAsync(int submissionId, ReturnDecisionRequest request, CancellationToken cancellationToken = default);
    Task<SubmissionDetailDto> CompleteDistributionAsync(int submissionId, CompleteDistributionRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DocumentSnapshotDto>> GetSnapshotsAsync(int submissionId, CancellationToken cancellationToken = default);
    Task<DocumentDownloadResult> DownloadSnapshotAsync(int submissionId, int versionNumber, CancellationToken cancellationToken = default);
    Task<DocumentDownloadResult> DownloadApprovedDocumentAsync(int submissionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditEntryDto>> GetAuditTrailAsync(int submissionId, CancellationToken cancellationToken = default);
}
