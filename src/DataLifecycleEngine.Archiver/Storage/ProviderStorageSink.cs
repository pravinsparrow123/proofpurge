using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Core.Storage;

namespace DataLifecycleEngine.Archiver.Storage;

/// <summary>
/// Adapts any IStorageProvider (local filesystem or Azure Blob Storage) to IStorageSink
/// for streaming Parquet archives and reading them back during restore.
/// </summary>
public sealed class ProviderStorageSink : IStorageSink
{
    private readonly IStorageProvider _provider;
    private readonly string? _accessTier;

    public ProviderStorageSink(IStorageProvider provider, string? accessTier = null)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _accessTier = accessTier;
    }

    public Task<(string Location, string Checksum, long SizeBytes)> SaveArchiveAsync(
        string policyName,
        string tableName,
        Stream sourceStream,
        CancellationToken ct = default)
    {
        string relativePath = $"{policyName}/{tableName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.parquet";
        return _provider.UploadAsync(relativePath, sourceStream, _accessTier, ct);
    }

    public Task<Stream> OpenArchiveAsync(string pathOrUri, CancellationToken ct = default) =>
        _provider.OpenReadAsync(pathOrUri, ct);
}
