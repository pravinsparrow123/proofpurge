using System;
using System.Collections.Generic;

namespace DataLifecycleEngine.BlobStorage;

public sealed class BlobFileCandidate
{
    public string FullPath { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime LastWriteUtc { get; set; }
}

public sealed class BlobScanResult
{
    public string RuleName { get; set; } = string.Empty;
    public string SourceDirectory { get; set; } = string.Empty;
    public DateTime CutoffUtc { get; set; }
    public int FileCount { get; set; }
    public long TotalSizeBytes { get; set; }
    public Dictionary<string, int> CountByExtension { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<BlobFileCandidate> Candidates { get; set; } = new();
}

public sealed class BlobArchiveResult
{
    public string RuleName { get; set; } = string.Empty;
    public int FileCount { get; set; }
    public long OriginalSizeBytes { get; set; }
    public long CompressedZipBytes { get; set; }
    public string ArchiveZipPath { get; set; } = string.Empty;
    public string Sha256Checksum { get; set; } = string.Empty;
    public DateTime ArchivedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class BlobPurgeResult
{
    public string RuleName { get; set; } = string.Empty;
    public bool IsDryRun { get; set; }
    public bool AutoArchived { get; set; }
    public string? ArchiveZipPath { get; set; }
    public int FilesDeleted { get; set; }
    public long BytesFreed { get; set; }
    public TimeSpan Duration { get; set; }
}

public sealed class BlobRestoreResult
{
    public string RuleName { get; set; } = string.Empty;
    public string ArchiveZipPath { get; set; } = string.Empty;
    public int FilesRestored { get; set; }
    public int FilesSkippedExisting { get; set; }
    public long BytesRestored { get; set; }
}
