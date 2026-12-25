namespace CountryDocumentSubmission.Api.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "DocumentStorage";

    public string RootPath { get; set; } = "App_Data/storage";
    public long MaxFileSizeBytes { get; set; } = 20 * 1024 * 1024; // 20 MB
    public string[] AllowedExtensions { get; set; } = [".pdf", ".docx", ".doc", ".txt", ".md"];
}

public sealed record StoredFileMetadata(
    string StorageKey,
    long SizeBytes,
    string Sha256Hash);

public interface IDocumentStorage
{
    Task<StoredFileMetadata> SaveDraftAsync(
        int submissionId,
        string originalFileName,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<StoredFileMetadata> FreezeSnapshotAsync(
        int submissionId,
        int versionNumber,
        string sourceDraftStorageKey,
        string originalFileName,
        CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}
