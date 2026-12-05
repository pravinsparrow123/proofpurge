using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace DataLifecycleEngine.Core.Storage;

public sealed class StoredObjectInfo
{
    public string Path { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime LastModifiedUtc { get; set; }
}

public interface IStorageProvider
{
    string ProviderName { get; }
    Task<List<StoredObjectInfo>> ListAsync(string? prefix = null, bool recursive = true, CancellationToken ct = default);
    Task<bool> ExistsAsync(string path, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string path, CancellationToken ct = default);
    Task<(string Location, string Checksum, long SizeBytes)> UploadAsync(string path, Stream content, string? accessTier = null, CancellationToken ct = default);
    Task<bool> DeleteAsync(string path, CancellationToken ct = default);
}
