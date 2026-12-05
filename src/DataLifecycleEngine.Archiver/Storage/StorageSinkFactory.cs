using System;
using System.IO;
using DataLifecycleEngine.Core.Config;
using DataLifecycleEngine.Core.Storage;

namespace DataLifecycleEngine.Archiver.Storage;

public static class StorageSinkFactory
{
    public static IStorageSink CreateSink(StorageSinkConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        return config.Type.ToLowerInvariant() switch
        {
            "local" => new LocalStorageSink(config.LocalPath),
            "s3" or "aws" => CreateS3OrFallback(config),
            "azure" or "blob" => CreateAzureSink(config),
            _ => new LocalStorageSink(config.LocalPath)
        };
    }

    private static IStorageSink CreateS3OrFallback(StorageSinkConfig config)
    {
        string basePath = !string.IsNullOrWhiteSpace(config.Prefix)
            ? Path.Combine(config.LocalPath, config.Prefix)
            : config.LocalPath;

        return new LocalStorageSink(basePath);
    }

    private static IStorageSink CreateAzureSink(StorageSinkConfig config)
    {
        string? container = config.Container ?? config.Bucket;
        bool hasAzureCreds = !string.IsNullOrWhiteSpace(config.AzureConnectionString)
                             || !string.IsNullOrWhiteSpace(config.AccountUrl)
                             || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING"));

        if (!string.IsNullOrWhiteSpace(container) && hasAzureCreds)
        {
            var provider = AzureBlobStorageProvider.Create(
                config.AzureConnectionString,
                config.AccountUrl,
                container,
                config.Prefix,
                config.AccessTier);
            return new ProviderStorageSink(provider, config.AccessTier);
        }

        // Offline fallback to partitioned local staging when no Azure credentials are supplied
        string basePath = !string.IsNullOrWhiteSpace(config.Prefix)
            ? Path.Combine(config.LocalPath, config.Prefix)
            : config.LocalPath;
        return new LocalStorageSink(basePath);
    }
}
