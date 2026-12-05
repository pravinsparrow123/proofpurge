using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Core;
using DataLifecycleEngine.Core.Config;
using DataLifecycleEngine.Core.Storage;

namespace DataLifecycleEngine.BlobStorage;

/// <summary>
/// Provider-agnostic engine for scanning, archiving (ZIP + SHA-256), purging, and idempotently
/// restoring unstructured blob/file storage (PDFs, images, videos, trace &amp; log files) across
/// local/NAS directories and Azure Blob Storage containers.
/// </summary>
public sealed class BlobLifecycleEngine
{
    private readonly IStorageProvider _archiveProvider;
    private readonly IStorageProvider? _explicitSourceProvider;
    private readonly string _archiveBaseDir;

    public BlobLifecycleEngine(string archiveBaseDir = "./archives")
    {
        _archiveBaseDir = Path.GetFullPath(archiveBaseDir);
        _archiveProvider = new LocalFileStorageProvider(_archiveBaseDir);
    }

    public BlobLifecycleEngine(IStorageProvider sourceProvider, IStorageProvider? archiveProvider = null, string archiveBaseDir = "./archives")
    {
        _explicitSourceProvider = sourceProvider ?? throw new ArgumentNullException(nameof(sourceProvider));
        _archiveBaseDir = Path.GetFullPath(archiveBaseDir);
        _archiveProvider = archiveProvider ?? new LocalFileStorageProvider(_archiveBaseDir);
    }

    public static IStorageProvider CreateSourceProvider(BlobTargetConfig rule, StorageSinkConfig? sinkConfig = null)
    {
        if (string.Equals(rule.Provider, "azure", StringComparison.OrdinalIgnoreCase))
        {
            string container = rule.Container ?? sinkConfig?.Container ?? sinkConfig?.Bucket ?? "proofpurge-blobs";
            return AzureBlobStorageProvider.Create(
                sinkConfig?.AzureConnectionString,
                sinkConfig?.AccountUrl,
                container,
                rule.Prefix,
                rule.AccessTier ?? sinkConfig?.AccessTier);
        }

        return new LocalFileStorageProvider(rule.SourceDirectory);
    }

    public BlobScanResult Scan(BlobTargetConfig rule) =>
        ScanAsync(rule).GetAwaiter().GetResult();

    public async Task<BlobScanResult> ScanAsync(BlobTargetConfig rule, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rule);

        DateTime cutoffUtc = DateHelper.CalculateCutoffDate(rule.RetentionCutoff);
        var sourceProvider = _explicitSourceProvider ?? CreateSourceProvider(rule);

        var result = new BlobScanResult
        {
            RuleName = rule.Name,
            SourceDirectory = sourceProvider.ProviderName == "azure"
                ? $"azure://{rule.Container}/{rule.Prefix}".TrimEnd('/')
                : Path.GetFullPath(rule.SourceDirectory),
            CutoffUtc = cutoffUtc
        };

        var normalizedExts = NormalizeExtensions(rule.Extensions);
        var objects = await sourceProvider.ListAsync(
            sourceProvider.ProviderName == "azure" ? null : rule.SourceDirectory,
            rule.Recursive,
            ct);

        foreach (var obj in objects)
        {
            string ext = Path.GetExtension(obj.RelativePath).ToLowerInvariant();
            if (!MatchesExtension(ext, normalizedExts)) continue;
            if (obj.LastModifiedUtc >= cutoffUtc) continue;

            result.Candidates.Add(new BlobFileCandidate
            {
                FullPath = obj.Path,
                RelativePath = obj.RelativePath,
                Extension = string.IsNullOrEmpty(ext) ? "(none)" : ext,
                SizeBytes = obj.SizeBytes,
                LastWriteUtc = obj.LastModifiedUtc
            });

            result.FileCount++;
            result.TotalSizeBytes += obj.SizeBytes;

            string extKey = string.IsNullOrEmpty(ext) ? "(none)" : ext;
            result.CountByExtension[extKey] = result.CountByExtension.GetValueOrDefault(extKey) + 1;
        }

        return result;
    }

    public async Task<BlobArchiveResult> ArchiveAsync(BlobTargetConfig rule, CancellationToken ct = default)
    {
        var scan = await ScanAsync(rule, ct);
        if (scan.FileCount == 0)
        {
            return new BlobArchiveResult
            {
                RuleName = rule.Name,
                FileCount = 0,
                OriginalSizeBytes = 0,
                CompressedZipBytes = 0,
                ArchiveZipPath = "N/A",
                Sha256Checksum = string.Empty
            };
        }

        var sourceProvider = _explicitSourceProvider ?? CreateSourceProvider(rule);
        string zipRelPath = $"blobs/{SanitizeFileName(rule.Name)}/{SanitizeFileName(rule.Name)}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.blobs.zip";

        await using var zipMem = new MemoryStream();
        using (var archive = new ZipArchive(zipMem, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var candidate in scan.Candidates)
            {
                ct.ThrowIfCancellationRequested();
                string entryName = candidate.RelativePath.Replace('\\', '/');
                var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                await using var entryStream = entry.Open();
                await using var srcStream = await sourceProvider.OpenReadAsync(candidate.FullPath, ct);
                await srcStream.CopyToAsync(entryStream, ct);
            }
        }

        zipMem.Position = 0;
        var (location, checksum, compressedBytes) = await _archiveProvider.UploadAsync(zipRelPath, zipMem, rule.AccessTier, ct);

        return new BlobArchiveResult
        {
            RuleName = rule.Name,
            FileCount = scan.FileCount,
            OriginalSizeBytes = scan.TotalSizeBytes,
            CompressedZipBytes = compressedBytes,
            ArchiveZipPath = location,
            Sha256Checksum = checksum,
            ArchivedAtUtc = DateTime.UtcNow
        };
    }

    public async Task<BlobPurgeResult> PurgeAsync(BlobTargetConfig rule, bool dryRun, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var scan = await ScanAsync(rule, ct);

        if (dryRun || scan.FileCount == 0)
        {
            sw.Stop();
            return new BlobPurgeResult
            {
                RuleName = rule.Name,
                IsDryRun = dryRun,
                FilesDeleted = scan.FileCount,
                BytesFreed = scan.TotalSizeBytes,
                Duration = sw.Elapsed
            };
        }

        bool autoArchived = false;
        string? archiveZip = await GetLatestArchiveZipAsync(rule.Name, ct);
        if (rule.ArchiveBeforePurge && string.IsNullOrEmpty(archiveZip))
        {
            var archRes = await ArchiveAsync(rule, ct);
            archiveZip = archRes.ArchiveZipPath;
            autoArchived = true;
        }

        var sourceProvider = _explicitSourceProvider ?? CreateSourceProvider(rule);
        int deleted = 0;
        long bytesFreed = 0;

        foreach (var candidate in scan.Candidates)
        {
            ct.ThrowIfCancellationRequested();
            if (await sourceProvider.DeleteAsync(candidate.FullPath, ct))
            {
                deleted++;
                bytesFreed += candidate.SizeBytes;
            }
        }

        sw.Stop();
        return new BlobPurgeResult
        {
            RuleName = rule.Name,
            IsDryRun = false,
            AutoArchived = autoArchived,
            ArchiveZipPath = archiveZip,
            FilesDeleted = deleted,
            BytesFreed = bytesFreed,
            Duration = sw.Elapsed
        };
    }

    public BlobRestoreResult Restore(BlobTargetConfig rule, string? explicitZipPath = null) =>
        RestoreAsync(rule, explicitZipPath).GetAwaiter().GetResult();

    public async Task<BlobRestoreResult> RestoreAsync(BlobTargetConfig rule, string? explicitZipPath = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rule);

        string? zipPath = !string.IsNullOrWhiteSpace(explicitZipPath)
            ? explicitZipPath
            : await GetLatestArchiveZipAsync(rule.Name, ct);

        if (string.IsNullOrWhiteSpace(zipPath))
        {
            throw new FileNotFoundException(
                $"No blob archive ZIP found for rule '{rule.Name}'. Run 'proofpurge blobs -a archive' first or pass -f <path-to-archive.blobs.zip>.");
        }

        var sourceProvider = _explicitSourceProvider ?? CreateSourceProvider(rule);
        int restored = 0;
        int skipped = 0;
        long bytesRestored = 0;

        await using var zipStream = (!string.IsNullOrWhiteSpace(explicitZipPath) && File.Exists(explicitZipPath))
            ? File.OpenRead(explicitZipPath)
            : await _archiveProvider.OpenReadAsync(zipPath, ct);
        using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read);

        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;

            if (entry.FullName.Contains(".."))
                throw new InvalidOperationException($"Unsafe archive entry path detected: {entry.FullName}");

            if (await sourceProvider.ExistsAsync(entry.FullName, ct))
            {
                skipped++;
                continue;
            }

            await using var entryStream = entry.Open();
            await using var ms = new MemoryStream();
            await entryStream.CopyToAsync(ms, ct);
            ms.Position = 0;
            await sourceProvider.UploadAsync(entry.FullName, ms, null, ct);

            restored++;
            bytesRestored += entry.Length;
        }

        return new BlobRestoreResult
        {
            RuleName = rule.Name,
            ArchiveZipPath = zipPath,
            FilesRestored = restored,
            FilesSkippedExisting = skipped,
            BytesRestored = bytesRestored
        };
    }

    public string? GetLatestArchiveZip(string ruleName) =>
        GetLatestArchiveZipAsync(ruleName).GetAwaiter().GetResult();

    public async Task<string?> GetLatestArchiveZipAsync(string ruleName, CancellationToken ct = default)
    {
        string prefix = $"blobs/{SanitizeFileName(ruleName)}";
        var objects = await _archiveProvider.ListAsync(prefix, recursive: false, ct);
        return objects
            .Where(o => o.RelativePath.EndsWith(".blobs.zip", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(o => o.LastModifiedUtc)
            .FirstOrDefault()?.Path;
    }

    private static HashSet<string> NormalizeExtensions(IEnumerable<string> extensions)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in extensions)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string trimmed = raw.Trim();
            if (trimmed == "*" || trimmed == "*.*")
            {
                set.Add("*");
                continue;
            }
            if (trimmed.StartsWith("*.")) trimmed = trimmed[1..];
            if (!trimmed.StartsWith('.')) trimmed = "." + trimmed;
            set.Add(trimmed.ToLowerInvariant());
        }
        return set;
    }

    private static bool MatchesExtension(string ext, HashSet<string> allowed) =>
        allowed.Count == 0 || allowed.Contains("*") || allowed.Contains(ext);

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return string.IsNullOrWhiteSpace(name) ? "blob_rule" : name;
    }
}
