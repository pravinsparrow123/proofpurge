using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Core;
using DataLifecycleEngine.Core.Config;

namespace DataLifecycleEngine.BlobStorage;

/// <summary>
/// Standalone module for scanning, archiving (ZIP + SHA-256), purging, and idempotently
/// restoring unstructured blob/file storage (PDFs, images, videos, trace &amp; log files).
/// </summary>
public sealed class BlobLifecycleEngine
{
    private readonly string _archiveBaseDir;

    public BlobLifecycleEngine(string archiveBaseDir = "./archives")
    {
        _archiveBaseDir = Path.GetFullPath(archiveBaseDir);
    }

    public BlobScanResult Scan(BlobTargetConfig rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        DateTime cutoffUtc = DateHelper.CalculateCutoffDate(rule.RetentionCutoff);
        var result = new BlobScanResult
        {
            RuleName = rule.Name,
            SourceDirectory = Path.GetFullPath(rule.SourceDirectory),
            CutoffUtc = cutoffUtc
        };

        if (!Directory.Exists(result.SourceDirectory))
        {
            return result;
        }

        var normalizedExts = NormalizeExtensions(rule.Extensions);
        var searchOption = rule.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        foreach (var filePath in Directory.EnumerateFiles(result.SourceDirectory, "*", searchOption))
        {
            var fi = new FileInfo(filePath);
            string ext = fi.Extension.ToLowerInvariant();

            if (!MatchesExtension(ext, normalizedExts))
            {
                continue;
            }

            if (fi.LastWriteTimeUtc >= cutoffUtc)
            {
                continue;
            }

            result.Candidates.Add(new BlobFileCandidate
            {
                FullPath = fi.FullName,
                RelativePath = Path.GetRelativePath(result.SourceDirectory, fi.FullName),
                Extension = string.IsNullOrEmpty(ext) ? "(none)" : ext,
                SizeBytes = fi.Length,
                LastWriteUtc = fi.LastWriteTimeUtc
            });

            result.FileCount++;
            result.TotalSizeBytes += fi.Length;

            string extKey = string.IsNullOrEmpty(ext) ? "(none)" : ext;
            result.CountByExtension[extKey] = result.CountByExtension.GetValueOrDefault(extKey) + 1;
        }

        return result;
    }

    public async Task<BlobArchiveResult> ArchiveAsync(BlobTargetConfig rule, CancellationToken ct = default)
    {
        var scan = Scan(rule);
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

        string blobArchiveDir = GetRuleArchiveDir(rule.Name);
        Directory.CreateDirectory(blobArchiveDir);

        string zipName = $"{SanitizeFileName(rule.Name)}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.blobs.zip";
        string zipPath = Path.Combine(blobArchiveDir, zipName);

        await using (var zipStream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
        {
            foreach (var candidate in scan.Candidates)
            {
                ct.ThrowIfCancellationRequested();
                string entryName = candidate.RelativePath.Replace('\\', '/');
                archive.CreateEntryFromFile(candidate.FullPath, entryName, CompressionLevel.Optimal);
            }
        }

        string sha256 = await ComputeFileSha256Async(zipPath, ct);
        var zipInfo = new FileInfo(zipPath);

        return new BlobArchiveResult
        {
            RuleName = rule.Name,
            FileCount = scan.FileCount,
            OriginalSizeBytes = scan.TotalSizeBytes,
            CompressedZipBytes = zipInfo.Length,
            ArchiveZipPath = zipPath,
            Sha256Checksum = sha256,
            ArchivedAtUtc = DateTime.UtcNow
        };
    }

    public async Task<BlobPurgeResult> PurgeAsync(BlobTargetConfig rule, bool dryRun, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var scan = Scan(rule);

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

        // Pre-Purge Safety Guard: ensure a ZIP backup exists before deleting blobs
        bool autoArchived = false;
        string? archiveZip = GetLatestArchiveZip(rule.Name);
        if (rule.ArchiveBeforePurge && string.IsNullOrEmpty(archiveZip))
        {
            var archRes = await ArchiveAsync(rule, ct);
            archiveZip = archRes.ArchiveZipPath;
            autoArchived = true;
        }

        int deleted = 0;
        long bytesFreed = 0;

        foreach (var candidate in scan.Candidates)
        {
            ct.ThrowIfCancellationRequested();
            if (File.Exists(candidate.FullPath))
            {
                File.Delete(candidate.FullPath);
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

    /// <summary>
    /// Idempotently restores deleted blobs from the latest (or specified) ZIP archive back into SourceDirectory,
    /// skipping any files that already exist on disk.
    /// </summary>
    public BlobRestoreResult Restore(BlobTargetConfig rule, string? explicitZipPath = null)
    {
        ArgumentNullException.ThrowIfNull(rule);

        string? zipPath = !string.IsNullOrWhiteSpace(explicitZipPath)
            ? Path.GetFullPath(explicitZipPath)
            : GetLatestArchiveZip(rule.Name);

        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
        {
            throw new FileNotFoundException($"No blob archive ZIP found for rule '{rule.Name}'.");
        }

        string targetRoot = Path.GetFullPath(rule.SourceDirectory);
        Directory.CreateDirectory(targetRoot);

        int restored = 0;
        int skipped = 0;
        long bytesRestored = 0;

        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            string destPath = Path.GetFullPath(Path.Combine(targetRoot, entry.FullName));
            if (!destPath.StartsWith(targetRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Unsafe archive entry path detected: {entry.FullName}");
            }

            if (File.Exists(destPath))
            {
                skipped++;
                continue;
            }

            string? parentDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            entry.ExtractToFile(destPath, overwrite: false);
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

    public string? GetLatestArchiveZip(string ruleName)
    {
        string dir = GetRuleArchiveDir(ruleName);
        if (!Directory.Exists(dir)) return null;

        return Directory.GetFiles(dir, "*.blobs.zip")
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault()?.FullName;
    }

    private string GetRuleArchiveDir(string ruleName) =>
        Path.Combine(_archiveBaseDir, "blobs", SanitizeFileName(ruleName));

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

    private static async Task<string> ComputeFileSha256Async(string filePath, CancellationToken ct)
    {
        using var sha256 = SHA256.Create();
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        byte[] hash = await sha256.ComputeHashAsync(stream, ct);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
