using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace DataLifecycleEngine.Core.Storage;

public sealed class AzureBlobStorageProvider : IStorageProvider
{
    private readonly BlobContainerClient _containerClient;
    private readonly string _basePrefix;
    private readonly string? _defaultAccessTier;

    public AzureBlobStorageProvider(
        BlobContainerClient containerClient,
        string? basePrefix = null,
        string? defaultAccessTier = null)
    {
        _containerClient = containerClient ?? throw new ArgumentNullException(nameof(containerClient));
        _basePrefix = (basePrefix ?? string.Empty).Trim('/');
        _defaultAccessTier = defaultAccessTier;
    }

    public const string AzuriteConnectionString =
        "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;BlobEndpoint=http://127.0.0.1:10000/devstoreaccount1;";

    public static string NormalizeConnectionString(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return connectionString;

        return connectionString.Trim().Equals("UseDevelopmentStorage=true", StringComparison.OrdinalIgnoreCase)
            ? AzuriteConnectionString
            : connectionString;
    }

    public static AzureBlobStorageProvider Create(
        string? connectionString,
        string? accountUrl,
        string containerName,
        string? basePrefix = null,
        string? accessTier = null)
    {
        if (string.IsNullOrWhiteSpace(containerName))
            throw new ArgumentException("Azure Blob container name is required.", nameof(containerName));

        BlobContainerClient containerClient;
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            containerClient = new BlobContainerClient(NormalizeConnectionString(connectionString), containerName);
        }
        else if (!string.IsNullOrWhiteSpace(accountUrl))
        {
            var uri = new Uri($"{accountUrl.TrimEnd('/')}/{containerName}");
            containerClient = new BlobContainerClient(uri, new DefaultAzureCredential());
        }
        else
        {
            string? envConn = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING");
            if (!string.IsNullOrWhiteSpace(envConn))
            {
                containerClient = new BlobContainerClient(NormalizeConnectionString(envConn), containerName);
            }
            else
            {
                throw new InvalidOperationException(
                    "Azure Blob Storage requires azure_connection_string, AZURE_STORAGE_CONNECTION_STRING, or account_url (Managed Identity).");
            }
        }

        return new AzureBlobStorageProvider(containerClient, basePrefix, accessTier);
    }

    public string ProviderName => "azure";

    public async Task<List<StoredObjectInfo>> ListAsync(string? prefix = null, bool recursive = true, CancellationToken ct = default)
    {
        string fullPrefix = CombinePrefix(prefix);
        var items = new List<StoredObjectInfo>();

        await foreach (var blob in _containerClient.GetBlobsAsync(prefix: string.IsNullOrEmpty(fullPrefix) ? null : fullPrefix, cancellationToken: ct))
        {
            if (!recursive)
            {
                string rel = string.IsNullOrEmpty(fullPrefix) ? blob.Name : blob.Name[fullPrefix.Length..].TrimStart('/');
                if (rel.Contains('/')) continue;
            }

            string relativePath = string.IsNullOrEmpty(_basePrefix) || !blob.Name.StartsWith(_basePrefix + "/", StringComparison.OrdinalIgnoreCase)
                ? blob.Name
                : blob.Name[(_basePrefix.Length + 1)..];

            items.Add(new StoredObjectInfo
            {
                Path = $"azure://{_containerClient.Name}/{blob.Name}",
                RelativePath = relativePath,
                SizeBytes = blob.Properties.ContentLength ?? 0,
                LastModifiedUtc = blob.Properties.LastModified?.UtcDateTime ?? DateTime.UtcNow
            });
        }

        return items;
    }

    public async Task<bool> ExistsAsync(string path, CancellationToken ct = default)
    {
        var blobClient = _containerClient.GetBlobClient(NormalizeBlobName(path));
        var resp = await blobClient.ExistsAsync(ct);
        return resp.Value;
    }

    public async Task<Stream> OpenReadAsync(string path, CancellationToken ct = default)
    {
        var blobClient = _containerClient.GetBlobClient(NormalizeBlobName(path));
        var ms = new MemoryStream();
        await blobClient.DownloadToAsync(ms, ct);
        ms.Position = 0;
        return ms;
    }

    public async Task<(string Location, string Checksum, long SizeBytes)> UploadAsync(
        string path,
        Stream content,
        string? accessTier = null,
        CancellationToken ct = default)
    {
        await _containerClient.CreateIfNotExistsAsync(cancellationToken: ct);
        string blobName = NormalizeBlobName(path);
        var blobClient = _containerClient.GetBlobClient(blobName);

        if (content.CanSeek) content.Position = 0;

        // Compute SHA-256 and buffer length cleanly before streaming upload
        using var sha256 = SHA256.Create();
        await using var uploadBuffer = new MemoryStream();
        await content.CopyToAsync(uploadBuffer, ct);
        long sizeBytes = uploadBuffer.Length;
        uploadBuffer.Position = 0;
        byte[] hash = await sha256.ComputeHashAsync(uploadBuffer, ct);
        string checksum = Convert.ToHexString(hash).ToLowerInvariant();

        uploadBuffer.Position = 0;
        var options = new BlobUploadOptions();
        string? tierStr = accessTier ?? _defaultAccessTier;
        if (!string.IsNullOrWhiteSpace(tierStr))
        {
            options.AccessTier = tierStr.Trim().ToLowerInvariant() switch
            {
                "hot" => AccessTier.Hot,
                "cool" => AccessTier.Cool,
                "cold" => AccessTier.Cold,
                "archive" => AccessTier.Archive,
                _ => new AccessTier(tierStr.Trim())
            };
        }

        await blobClient.UploadAsync(uploadBuffer, options, ct);
        return ($"azure://{_containerClient.Name}/{blobName}", checksum, sizeBytes);
    }

    public async Task<bool> DeleteAsync(string path, CancellationToken ct = default)
    {
        var blobClient = _containerClient.GetBlobClient(NormalizeBlobName(path));
        var resp = await blobClient.DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: ct);
        return resp.Value;
    }

    private string CombinePrefix(string? subPrefix)
    {
        string cleanSub = (subPrefix ?? string.Empty).Trim('/');
        if (string.IsNullOrEmpty(_basePrefix)) return cleanSub;
        if (string.IsNullOrEmpty(cleanSub)) return _basePrefix;
        return $"{_basePrefix}/{cleanSub}";
    }

    private string NormalizeBlobName(string path)
    {
        string prefixUri = $"azure://{_containerClient.Name}/";
        if (path.StartsWith(prefixUri, StringComparison.OrdinalIgnoreCase))
        {
            return path[prefixUri.Length..].TrimStart('/');
        }
        return CombinePrefix(path.Replace('\\', '/'));
    }
}
