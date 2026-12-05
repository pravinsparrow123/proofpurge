using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Core.Config;
using DataLifecycleEngine.Core.Storage;

namespace DataLifecycleEngine.BlobStorage;

/// <summary>
/// Archives, deletes, and restores external blobs referenced by database columns
/// (e.g. Invoices.PdfBlobPath -> Azure container 'invoices' or local directory).
/// </summary>
public sealed class LinkedBlobCoordinator
{
    private readonly IStorageProvider _archiveProvider;

    public LinkedBlobCoordinator(IStorageProvider? archiveProvider = null, string archiveBaseDir = "./archives")
    {
        _archiveProvider = archiveProvider ?? new LocalFileStorageProvider(archiveBaseDir);
    }

    public static IStorageProvider ResolveLinkedProvider(LinkedBlobColumnConfig link, StorageSinkConfig? sinkConfig = null)
    {
        if (string.Equals(link.Provider, "azure", StringComparison.OrdinalIgnoreCase))
        {
            string container = link.Container ?? sinkConfig?.Container ?? sinkConfig?.Bucket ?? "proofpurge-linked-blobs";
            return AzureBlobStorageProvider.Create(
                sinkConfig?.AzureConnectionString,
                sinkConfig?.AccountUrl,
                container,
                link.Prefix,
                sinkConfig?.AccessTier);
        }

        return new LocalFileStorageProvider(link.BaseDirectory ?? sinkConfig?.LocalPath ?? ".");
    }

    public async Task<BlobArchiveResult> ArchiveLinkedBlobsAsync(
        string policyName,
        LinkedBlobColumnConfig link,
        IReadOnlyList<string> blobPaths,
        IStorageProvider? sourceOverride = null,
        StorageSinkConfig? sinkConfig = null,
        CancellationToken ct = default)
    {
        var distinct = blobPaths.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinct.Count == 0)
        {
            return new BlobArchiveResult { RuleName = $"{policyName}_{link.Table}_{link.PathColumn}", ArchiveZipPath = "N/A" };
        }

        var source = sourceOverride ?? ResolveLinkedProvider(link, sinkConfig);
        await using var zipMem = new MemoryStream();
        int count = 0;
        long totalBytes = 0;

        using (var archive = new ZipArchive(zipMem, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var path in distinct)
            {
                ct.ThrowIfCancellationRequested();
                if (!await source.ExistsAsync(path, ct)) continue;

                await using var src = await source.OpenReadAsync(path, ct);
                var entry = archive.CreateEntry(path.Replace('\\', '/').TrimStart('/'), CompressionLevel.Optimal);
                await using var entryStream = entry.Open();
                await src.CopyToAsync(entryStream, ct);
                count++;
                totalBytes += src.CanSeek ? src.Length : 0;
            }
        }

        if (count == 0)
        {
            return new BlobArchiveResult { RuleName = $"{policyName}_{link.Table}_{link.PathColumn}", ArchiveZipPath = "N/A" };
        }

        zipMem.Position = 0;
        string relZip = $"blobs/{policyName}/linked_{link.Table}_{link.PathColumn}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.blobs.zip";
        var (loc, sha, zipBytes) = await _archiveProvider.UploadAsync(relZip, zipMem, sinkConfig?.AccessTier, ct);

        return new BlobArchiveResult
        {
            RuleName = $"{policyName}_{link.Table}_{link.PathColumn}",
            FileCount = count,
            OriginalSizeBytes = totalBytes,
            CompressedZipBytes = zipBytes,
            ArchiveZipPath = loc,
            Sha256Checksum = sha
        };
    }

    public async Task<int> DeleteLinkedBlobsAsync(
        LinkedBlobColumnConfig link,
        IReadOnlyList<string> blobPaths,
        IStorageProvider? sourceOverride = null,
        StorageSinkConfig? sinkConfig = null,
        CancellationToken ct = default)
    {
        var source = sourceOverride ?? ResolveLinkedProvider(link, sinkConfig);
        int deleted = 0;
        foreach (var path in blobPaths.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            if (await source.DeleteAsync(path, ct)) deleted++;
        }
        return deleted;
    }

    public async Task<BlobRestoreResult> RestoreLinkedBlobsAsync(
        string archiveZipPath,
        LinkedBlobColumnConfig link,
        IStorageProvider? targetOverride = null,
        StorageSinkConfig? sinkConfig = null,
        CancellationToken ct = default)
    {
        var target = targetOverride ?? ResolveLinkedProvider(link, sinkConfig);
        int restored = 0;
        int skipped = 0;
        long bytes = 0;

        await using var zipStream = await _archiveProvider.OpenReadAsync(archiveZipPath, ct);
        using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read);

        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            if (await target.ExistsAsync(entry.FullName, ct))
            {
                skipped++;
                continue;
            }

            await using var entryStream = entry.Open();
            await using var ms = new MemoryStream();
            await entryStream.CopyToAsync(ms, ct);
            ms.Position = 0;
            await target.UploadAsync(entry.FullName, ms, null, ct);
            restored++;
            bytes += entry.Length;
        }

        return new BlobRestoreResult
        {
            RuleName = $"{link.Table}.{link.PathColumn}",
            ArchiveZipPath = archiveZipPath,
            FilesRestored = restored,
            FilesSkippedExisting = skipped,
            BytesRestored = bytes
        };
    }
}
