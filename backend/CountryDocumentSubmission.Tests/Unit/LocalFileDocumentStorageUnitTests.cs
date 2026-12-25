using System.Text;
using CountryDocumentSubmission.Api.Constants;
using CountryDocumentSubmission.Api.Exceptions;
using CountryDocumentSubmission.Api.Storage;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CountryDocumentSubmission.Tests.Unit;

public sealed class LocalFileDocumentStorageUnitTests : IDisposable
{
    private readonly string _tempRoot;

    public LocalFileDocumentStorageUnitTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "CountryDocStorageUnitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public async Task SaveDraftAndFreezeSnapshot_CreatesImmutableCopyWithMatchingSha256()
    {
        var storage = CreateStorage();
        const string payload = "Freedonia decision memo content v1.";
        await using var input = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        var draft = await storage.SaveDraftAsync(submissionId: 7, "memo.txt", input);
        Assert.Equal(payload.Length, draft.SizeBytes);
        Assert.Equal(64, draft.Sha256Hash.Length);
        Assert.Contains("submission_7/drafts/", draft.StorageKey);

        var snapshot = await storage.FreezeSnapshotAsync(submissionId: 7, versionNumber: 1, draft.StorageKey, "memo.txt");
        Assert.Equal(draft.SizeBytes, snapshot.SizeBytes);
        Assert.Equal(draft.Sha256Hash, snapshot.Sha256Hash);
        Assert.Contains("submission_7/snapshots/v1_", snapshot.StorageKey);
        Assert.NotEqual(draft.StorageKey, snapshot.StorageKey);

        await using var readStream = await storage.OpenReadAsync(snapshot.StorageKey);
        using var reader = new StreamReader(readStream, Encoding.UTF8);
        Assert.Equal(payload, await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task SaveDraft_RejectsEmptyFile()
    {
        var storage = CreateStorage();
        await using var empty = new MemoryStream([]);

        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => storage.SaveDraftAsync(1, "empty.txt", empty));
        Assert.Equal(ErrorCodes.EmptyFile, ex.ErrorCode);
    }

    [Fact]
    public async Task SaveDraft_RejectsOversizedFile()
    {
        var storage = CreateStorage(maxBytes: 10);
        await using var oversized = new MemoryStream(new byte[11]);

        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => storage.SaveDraftAsync(1, "big.txt", oversized));
        Assert.Equal(ErrorCodes.FileTooLarge, ex.ErrorCode);
    }

    [Fact]
    public async Task SaveDraft_RejectsDisallowedExtension()
    {
        var storage = CreateStorage();
        await using var stream = new MemoryStream("binary"u8.ToArray());

        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => storage.SaveDraftAsync(1, "script.exe", stream));
        Assert.Equal(ErrorCodes.UnsupportedFileType, ex.ErrorCode);
    }

    [Fact]
    public async Task OpenRead_BlocksPathTraversalKey()
    {
        var storage = CreateStorage();

        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => storage.OpenReadAsync("../outside-secret.txt"));
        Assert.Equal(ErrorCodes.InvalidStorageKey, ex.ErrorCode);
    }

    private LocalFileDocumentStorage CreateStorage(long maxBytes = 1024 * 1024)
    {
        var options = Options.Create(new StorageOptions
        {
            RootPath = _tempRoot,
            MaxFileSizeBytes = maxBytes,
            AllowedExtensions = [".pdf", ".docx", ".txt"]
        });

        return new LocalFileDocumentStorage(options, new FakeHostEnvironment(_tempRoot));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    private sealed class FakeHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
