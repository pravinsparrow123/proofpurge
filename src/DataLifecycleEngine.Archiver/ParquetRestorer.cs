using System;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Archiver.Storage;

namespace DataLifecycleEngine.Archiver;

/// <summary>
/// Dialect-aware Parquet restorer facade delegating to <see cref="SqlServerParquetRestorer"/>
/// or <see cref="PostgresParquetRestorer"/> based on database driver.
/// </summary>
public class ParquetRestorer : IParquetRestorer
{
    private readonly IParquetRestorer _inner;

    public event Action<string>? OnWarning;

    public ParquetRestorer(IStorageSink storageSink, string driver = "sqlserver")
    {
        _inner = Create(storageSink, driver);
        _inner.OnWarning += msg => OnWarning?.Invoke(msg);
    }

    public static IParquetRestorer Create(IStorageSink storageSink, string driver = "sqlserver")
    {
        return driver.Trim().ToLowerInvariant() switch
        {
            "postgres" or "postgresql" or "npgsql" => new PostgresParquetRestorer(storageSink),
            _ => new SqlServerParquetRestorer(storageSink)
        };
    }

    public Task<long> RestoreTableAsync(
        string connectionString,
        string archiveFilePath,
        string targetTable,
        string schema = "dbo",
        CancellationToken ct = default)
        => _inner.RestoreTableAsync(connectionString, archiveFilePath, targetTable, schema, ct);
}
