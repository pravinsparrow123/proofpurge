using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Archiver.Storage;
using Microsoft.Data.SqlClient;

namespace DataLifecycleEngine.Archiver;

/// <summary>
/// Restores archived Parquet files back into SQL Server using #RestoreStage, SqlBulkCopy,
/// composite-key NOT EXISTS deduplication, schema-drift reconciliation, and DBCC CHECKIDENT reseeding.
/// </summary>
public sealed class SqlServerParquetRestorer : IParquetRestorer
{
    private readonly IStorageSink _storageSink;

    public event Action<string>? OnWarning;

    public SqlServerParquetRestorer(IStorageSink storageSink)
    {
        _storageSink = storageSink;
    }

    public async Task<long> RestoreTableAsync(
        string connectionString,
        string archiveFilePath,
        string targetTable,
        string schema = "dbo",
        CancellationToken ct = default)
    {
        var dt = await ParquetRestoreHelper.ReadParquetToDataTableAsync(_storageSink, archiveFilePath, ct);
        if (dt.Rows.Count == 0)
            return 0;

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(ct);

        string fullTarget = $"[{schema}].[{targetTable}]";
        var liveColumns = await GetLiveColumnsAsync(conn, schema, targetTable, ct);
        if (liveColumns.Count > 0)
        {
            ParquetRestoreHelper.ReconcileSchemaDrift(dt, liveColumns, fullTarget, msg => OnWarning?.Invoke(msg));
        }

        var pkColumns = await GetPrimaryKeyColumnsAsync(conn, schema, targetTable, ct);
        if (pkColumns.Count == 0)
        {
            pkColumns.Add(dt.Columns[0].ColumnName);
        }

        var selfRef = await GetSelfReferencingFkAsync(conn, schema, targetTable, ct);
        if (selfRef != null)
        {
            dt = ParquetRestoreHelper.SortRowsTopDownForSelfReference(dt, selfRef.Value.ParentCol, selfRef.Value.ChildCol);
        }

        bool hasIdentity = await TableHasIdentityAsync(conn, schema, targetTable, ct);
        var activeColumns = dt.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToList();
        string stageTable = "#RestoreStage";
        string stageColList = string.Join(", ", activeColumns.Select(c => $"[{c}]"));

        await using (var cmd = new SqlCommand($"SELECT TOP 0 {stageColList} INTO {stageTable} FROM {fullTarget};", conn))
        {
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await BulkCopyAsync(conn, dt, stageTable, ct);

        string mergeSql = BuildMergeSql(schema, targetTable, stageTable, activeColumns, pkColumns, hasIdentity);
        await using var insertCmd = new SqlCommand(mergeSql, conn) { CommandTimeout = 300 };
        int insertedRows = await insertCmd.ExecuteNonQueryAsync(ct);

        if (hasIdentity)
        {
            await using var reseedCmd = new SqlCommand($"DBCC CHECKIDENT ('{schema}.{targetTable}', RESEED) WITH NO_INFOMSGS;", conn);
            await reseedCmd.ExecuteNonQueryAsync(ct);
        }

        return insertedRows < 0 ? 0 : insertedRows;
    }

    public static string BuildMergeSql(
        string schema,
        string targetTable,
        string stageTable,
        IReadOnlyList<string> columns,
        IReadOnlyList<string> pkColumns,
        bool hasIdentity)
    {
        string fullTarget = $"[{schema}].[{targetTable}]";
        string colList = string.Join(", ", columns.Select(c => $"[{c}]"));
        string selectList = string.Join(", ", columns.Select(c => $"s.[{c}]"));
        string pkMatch = string.Join(" AND ", pkColumns.Select(pk => $"t.[{pk}] = s.[{pk}]"));

        return hasIdentity
            ? $"SET IDENTITY_INSERT {fullTarget} ON;\nINSERT INTO {fullTarget} ({colList})\nSELECT {selectList} FROM {stageTable} s\nWHERE NOT EXISTS (SELECT 1 FROM {fullTarget} t WHERE {pkMatch});\nSET IDENTITY_INSERT {fullTarget} OFF;"
            : $"INSERT INTO {fullTarget} ({colList})\nSELECT {selectList} FROM {stageTable} s\nWHERE NOT EXISTS (SELECT 1 FROM {fullTarget} t WHERE {pkMatch});";
    }

    private static async Task BulkCopyAsync(SqlConnection conn, DataTable dt, string destinationTable, CancellationToken ct)
    {
        using var bulkCopy = new SqlBulkCopy(
            conn,
            SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.KeepNulls,
            null)
        {
            DestinationTableName = destinationTable,
            BatchSize = 2000,
            BulkCopyTimeout = 300
        };

        foreach (DataColumn col in dt.Columns)
        {
            bulkCopy.ColumnMappings.Add(col.ColumnName, col.ColumnName);
        }

        await bulkCopy.WriteToServerAsync(dt, ct);
    }

    private static async Task<List<string>> GetLiveColumnsAsync(
        SqlConnection conn,
        string schema,
        string table,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT c.name
            FROM sys.columns c
            WHERE c.object_id = OBJECT_ID(@FullName)
            ORDER BY c.column_id;";

        var cols = new List<string>();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@FullName", $"[{schema}].[{table}]");
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            cols.Add(reader.GetString(0));
        }
        return cols;
    }

    private static async Task<List<string>> GetPrimaryKeyColumnsAsync(
        SqlConnection conn,
        string schema,
        string table,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT c.name
            FROM sys.indexes i
            INNER JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
            INNER JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
            WHERE i.is_primary_key = 1
              AND i.object_id = OBJECT_ID(@FullName)
            ORDER BY ic.key_ordinal;";

        var cols = new List<string>();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@FullName", $"[{schema}].[{table}]");
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            cols.Add(reader.GetString(0));
        }
        return cols;
    }

    private static async Task<bool> TableHasIdentityAsync(
        SqlConnection conn,
        string schema,
        string table,
        CancellationToken ct)
    {
        const string sql = "SELECT ISNULL(OBJECTPROPERTY(OBJECT_ID(@FullName), 'TableHasIdentity'), 0);";
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@FullName", $"[{schema}].[{table}]");
        var res = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt32(res) == 1;
    }

    private static async Task<(string ChildCol, string ParentCol)?> GetSelfReferencingFkAsync(
        SqlConnection conn,
        string schema,
        string table,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT TOP 1 pc.name AS ChildCol, rc.name AS ParentCol
            FROM sys.foreign_keys fk
            INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
            INNER JOIN sys.columns pc ON fkc.parent_object_id = pc.object_id AND fkc.parent_column_id = pc.column_id
            INNER JOIN sys.columns rc ON fkc.referenced_object_id = rc.object_id AND fkc.referenced_column_id = rc.column_id
            WHERE fk.parent_object_id = OBJECT_ID(@FullName)
              AND fk.referenced_object_id = fk.parent_object_id;";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@FullName", $"[{schema}].[{table}]");
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return (reader.GetString(0), reader.GetString(1));
        }
        return null;
    }
}
