using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DataLifecycleEngine.Core.Storage;

public sealed class LocalFileStorageProvider : IStorageProvider
{
    private readonly string _baseDirectory;

    public LocalFileStorageProvider(string baseDirectory = "./archives")
    {
        _baseDirectory = Path.GetFullPath(baseDirectory);
    }

    public string ProviderName => "local";

    public Task<List<StoredObjectInfo>> ListAsync(string? prefix = null, bool recursive = true, CancellationToken ct = default)
    {
        string searchRoot = string.IsNullOrWhiteSpace(prefix)
            ? _baseDirectory
            : ResolveSafePath(prefix);

        var items = new List<StoredObjectInfo>();
        if (!Directory.Exists(searchRoot))
        {
            return Task.FromResult(items);
        }

        var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        foreach (var file in Directory.EnumerateFiles(searchRoot, "*", option))
        {
            ct.ThrowIfCancellationRequested();
            var fi = new FileInfo(file);
            items.Add(new StoredObjectInfo
            {
                Path = fi.FullName,
                RelativePath = Path.GetRelativePath(_baseDirectory, fi.FullName).Replace('\\', '/'),
                SizeBytes = fi.Length,
                LastModifiedUtc = fi.LastWriteTimeUtc
            });
        }

        return Task.FromResult(items);
    }

    public Task<bool> ExistsAsync(string path, CancellationToken ct = default)
    {
        string full = ResolveSafePath(path);
        return Task.FromResult(File.Exists(full));
    }

    public Task<Stream> OpenReadAsync(string path, CancellationToken ct = default)
    {
        string full = ResolveSafePath(path);
        if (!File.Exists(full))
        {
            throw new FileNotFoundException($"Storage object not found: {full}");
        }
        Stream stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        return Task.FromResult(stream);
    }

    public async Task<(string Location, string Checksum, long SizeBytes)> UploadAsync(
        string path,
        Stream content,
        string? accessTier = null,
        CancellationToken ct = default)
    {
        string full = ResolveSafePath(path);
        string? dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (content.CanSeek) content.Position = 0;

        using var sha256 = SHA256.Create();
        await using var fileStream = new FileStream(full, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

        var buffer = new byte[81920];
        int bytesRead;
        long totalBytes = 0;

        while ((bytesRead = await content.ReadAsync(buffer, ct)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
            sha256.TransformBlock(buffer, 0, bytesRead, null, 0);
            totalBytes += bytesRead;
        }

        sha256.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        string checksum = Convert.ToHexString(sha256.Hash ?? Array.Empty<byte>()).ToLowerInvariant();
        return (full, checksum, totalBytes);
    }

    public Task<bool> DeleteAsync(string path, CancellationToken ct = default)
    {
        string full = ResolveSafePath(path);
        if (!File.Exists(full)) return Task.FromResult(false);
        File.Delete(full);
        return Task.FromResult(true);
    }

    private string ResolveSafePath(string relativeOrFullPath)
    {
        if (Path.IsPathRooted(relativeOrFullPath))
        {
            return Path.GetFullPath(relativeOrFullPath);
        }

        string combined = Path.GetFullPath(Path.Combine(_baseDirectory, relativeOrFullPath));
        if (!combined.StartsWith(_baseDirectory, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Unsafe path traversal detected: {relativeOrFullPath}");
        }
        return combined;
    }
}
