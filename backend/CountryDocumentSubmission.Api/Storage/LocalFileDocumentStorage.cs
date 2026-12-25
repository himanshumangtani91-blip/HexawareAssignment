using System.Security.Cryptography;
using CountryDocumentSubmission.Api.Constants;
using CountryDocumentSubmission.Api.Exceptions;
using Microsoft.Extensions.Options;

namespace CountryDocumentSubmission.Api.Storage;

/// <summary>
/// Local filesystem implementation of <see cref="IDocumentStorage"/>.
/// Drafts and immutable snapshots are stored under separate keys so snapshots are never overwritten.
/// </summary>
public sealed class LocalFileDocumentStorage : IDocumentStorage
{
    private readonly string _rootFullPath;
    private readonly StorageOptions _options;

    public LocalFileDocumentStorage(IOptions<StorageOptions> options, IHostEnvironment environment)
    {
        _options = options.Value;
        var configuredRoot = string.IsNullOrWhiteSpace(_options.RootPath)
            ? "App_Data/storage"
            : _options.RootPath;

        _rootFullPath = Path.IsPathRooted(configuredRoot)
            ? Path.GetFullPath(configuredRoot)
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuredRoot));
    }

    public async Task<StoredFileMetadata> SaveDraftAsync(
        int submissionId,
        string originalFileName,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var extension = ValidateAndGetExtension(originalFileName);
        var storageKey = Path.Combine(
            $"submission_{submissionId}",
            "drafts",
            $"{Guid.NewGuid():N}{extension}");

        var fullPath = ResolveSafePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long totalBytes = 0;

        try
        {
            await using var fileStream = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);

            var buffer = new byte[81920];
            int bytesRead;
            while ((bytesRead = await content.ReadAsync(buffer, cancellationToken)) > 0)
            {
                totalBytes += bytesRead;
                if (totalBytes > _options.MaxFileSizeBytes)
                {
                    throw new ValidationException(
                        ErrorMessages.FileTooLarge(_options.MaxFileSizeBytes),
                        ErrorCodes.FileTooLarge);
                }

                sha256.AppendData(buffer, 0, bytesRead);
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            }
        }
        catch
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
            throw;
        }

        if (totalBytes == 0)
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
            throw new ValidationException(ErrorMessages.EmptyFile, ErrorCodes.EmptyFile);
        }

        var hashHex = Convert.ToHexStringLower(sha256.GetHashAndReset());
        return new StoredFileMetadata(storageKey.Replace('\\', '/'), totalBytes, hashHex);
    }

    public async Task<StoredFileMetadata> FreezeSnapshotAsync(
        int submissionId,
        int versionNumber,
        string sourceDraftStorageKey,
        string originalFileName,
        CancellationToken cancellationToken = default)
    {
        var sourcePath = ResolveSafePath(sourceDraftStorageKey);
        if (!File.Exists(sourcePath))
        {
            throw new NotFoundException(ErrorMessages.WorkingDocumentMissing, ErrorCodes.DocumentMissing);
        }

        var extension = ValidateAndGetExtension(originalFileName);
        var snapshotKey = Path.Combine(
            $"submission_{submissionId}",
            "snapshots",
            $"v{versionNumber}_{Guid.NewGuid():N}{extension}");

        var destinationPath = ResolveSafePath(snapshotKey);
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);

        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long totalBytes = 0;

        await using var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        await using var destinationStream = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);

        var buffer = new byte[81920];
        int bytesRead;
        while ((bytesRead = await sourceStream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            totalBytes += bytesRead;
            sha256.AppendData(buffer, 0, bytesRead);
            await destinationStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
        }

        var hashHex = Convert.ToHexStringLower(sha256.GetHashAndReset());
        return new StoredFileMetadata(snapshotKey.Replace('\\', '/'), totalBytes, hashHex);
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveSafePath(storageKey);
        if (!File.Exists(fullPath))
        {
            throw new NotFoundException(ErrorMessages.RequestedDocumentMissing, ErrorCodes.DocumentMissing);
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult(stream);
    }

    private string ValidateAndGetExtension(string fileName)
    {
        var extension = Path.GetExtension(fileName)?.ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(extension) ||
            !_options.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            throw new ValidationException(
                ErrorMessages.UnsupportedFileType(extension, _options.AllowedExtensions),
                ErrorCodes.UnsupportedFileType);
        }

        return extension;
    }

    private string ResolveSafePath(string storageKey)
    {
        var normalized = storageKey.Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(_rootFullPath, normalized));
        var rootWithSeparator = _rootFullPath.EndsWith(Path.DirectorySeparatorChar)
            ? _rootFullPath
            : _rootFullPath + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException(ErrorMessages.InvalidStorageKey, ErrorCodes.InvalidStorageKey);
        }

        return fullPath;
    }
}
