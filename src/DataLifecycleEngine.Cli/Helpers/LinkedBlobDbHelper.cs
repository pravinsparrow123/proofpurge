using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.BlobStorage;
using DataLifecycleEngine.Core.Config;
using DataLifecycleEngine.Core.Storage;
using Microsoft.Data.SqlClient;
using Npgsql;

namespace DataLifecycleEngine.Cli.Helpers;

/// <summary>
/// Queries database columns listed in <see cref="RetentionPolicy.LinkedBlobColumns"/>
/// and coordinates archive, purge, and restore via <see cref="LinkedBlobCoordinator"/>.
/// </summary>
public static class LinkedBlobDbHelper
{
    public static IStorageProvider CreateArchiveProvider(StorageSinkConfig sinkConfig)
    {
        if (string.Equals(sinkConfig.Type, "azure", StringComparison.OrdinalIgnoreCase) &&
            (!string.IsNullOrWhiteSpace(sinkConfig.AzureConnectionString) ||
             !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")) ||
             !string.IsNullOrWhiteSpace(sinkConfig.AccountUrl)))
        {
            string container = sinkConfig.Container ?? sinkConfig.Bucket ?? "proofpurge-archives";
            return AzureBlobStorageProvider.Create(
                sinkConfig.AzureConnectionString,
                sinkConfig.AccountUrl,
                container,
                basePrefix: null,
                accessTier: sinkConfig.AccessTier);
        }

        return new LocalFileStorageProvider(sinkConfig.LocalPath);
    }

    public static async Task<List<string>> QueryLinkedBlobPathsAsync(
        TargetDatabaseConfig db,
        RetentionPolicy policy,
        LinkedBlobColumnConfig link,
        CancellationToken ct = default)
    {
        var paths = new List<string>();
        bool isPostgres = db.Driver.Equals("postgres", StringComparison.OrdinalIgnoreCase) ||
                          db.Driver.Equals("postgresql", StringComparison.OrdinalIgnoreCase) ||
                          db.Driver.Equals("npgsql", StringComparison.OrdinalIgnoreCase);

        string schema = isPostgres ? "public" : "dbo";

        string tableRef = isPostgres
            ? $"\"{schema}\".\"{link.Table}\""
            : $"[{schema}].[{link.Table}]";
        string colRef = isPostgres
            ? $"\"{link.PathColumn}\""
            : $"[{link.PathColumn}]";

        bool filterByCutoff = string.Equals(link.Table, policy.RootTable, StringComparison.OrdinalIgnoreCase) &&
                              !string.IsNullOrWhiteSpace(policy.DateColumn);

        string sql = filterByCutoff
            ? (isPostgres
                ? $"SELECT DISTINCT {colRef} FROM {tableRef} WHERE {colRef} IS NOT NULL AND \"{policy.DateColumn}\" < @cutoff"
                : $"SELECT DISTINCT {colRef} FROM {tableRef} WHERE {colRef} IS NOT NULL AND [{policy.DateColumn}] < @cutoff")
            : $"SELECT DISTINCT {colRef} FROM {tableRef} WHERE {colRef} IS NOT NULL";

        await using DbConnection conn = isPostgres
            ? new NpgsqlConnection(db.ConnectionString)
            : new SqlConnection(db.ConnectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        if (filterByCutoff)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = "@cutoff";
            p.Value = ComputeCutoffUtc(policy.RetentionCutoff);
            cmd.Parameters.Add(p);
        }

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (!reader.IsDBNull(0))
            {
                string? val = reader.GetValue(0)?.ToString();
                if (!string.IsNullOrWhiteSpace(val))
                    paths.Add(val);
            }
        }

        return paths;
    }

    public static async Task<List<BlobArchiveResult>> ArchiveLinkedBlobsForPolicyAsync(
        RetentionConfiguration config,
        RetentionPolicy policy,
        CancellationToken ct = default)
    {
        var results = new List<BlobArchiveResult>();
        if (policy.LinkedBlobColumns.Count == 0) return results;

        var coordinator = new LinkedBlobCoordinator(CreateArchiveProvider(config.StorageSink), config.StorageSink.LocalPath);
        foreach (var link in policy.LinkedBlobColumns)
        {
            var paths = await QueryLinkedBlobPathsAsync(config.TargetDatabase, policy, link, ct);
            if (paths.Count == 0) continue;
            var res = await coordinator.ArchiveLinkedBlobsAsync(policy.Name, link, paths, sinkConfig: config.StorageSink, ct: ct);
            results.Add(res);
        }

        return results;
    }

    public static async Task<int> DeleteLinkedBlobsForPolicyAsync(
        RetentionConfiguration config,
        RetentionPolicy policy,
        CancellationToken ct = default)
    {
        if (policy.LinkedBlobColumns.Count == 0) return 0;

        int deleted = 0;
        var coordinator = new LinkedBlobCoordinator(CreateArchiveProvider(config.StorageSink), config.StorageSink.LocalPath);
        foreach (var link in policy.LinkedBlobColumns)
        {
            var paths = await QueryLinkedBlobPathsAsync(config.TargetDatabase, policy, link, ct);
            if (paths.Count == 0) continue;
            deleted += await coordinator.DeleteLinkedBlobsAsync(link, paths, sinkConfig: config.StorageSink, ct: ct);
        }

        return deleted;
    }

    public static async Task<int> RestoreLinkedBlobsForTableAsync(
        RetentionConfiguration config,
        string tableName,
        CancellationToken ct = default)
    {
        int restored = 0;
        var coordinator = new LinkedBlobCoordinator(CreateArchiveProvider(config.StorageSink), config.StorageSink.LocalPath);
        foreach (var policy in config.Policies)
        {
            foreach (var link in policy.LinkedBlobColumns.Where(l =>
                         string.Equals(l.Table, tableName, StringComparison.OrdinalIgnoreCase)))
            {
                var res = await coordinator.RestoreLinkedBlobsAsync(policy.Name, link, sinkConfig: config.StorageSink, ct: ct);
                restored += res.FilesRestored;
            }
        }

        return restored;
    }

    private static DateTime ComputeCutoffUtc(string interval)
    {
        string trimmed = (interval ?? "90d").Trim().ToLowerInvariant();
        if (trimmed.EndsWith('y') && int.TryParse(trimmed[..^1], out int years))
            return DateTime.UtcNow.AddYears(-years);
        if (trimmed.EndsWith('m') && int.TryParse(trimmed[..^1], out int months))
            return DateTime.UtcNow.AddMonths(-months);
        if (trimmed.EndsWith('d') && int.TryParse(trimmed[..^1], out int days))
            return DateTime.UtcNow.AddDays(-days);
        return DateTime.UtcNow.AddDays(-90);
    }
}
