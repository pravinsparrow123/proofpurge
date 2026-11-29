using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Archiver.Storage;
using Microsoft.Data.SqlClient;
using Parquet.Serialization;

namespace DataLifecycleEngine.Archiver;

public class ParquetRestorer
{
    private readonly IStorageSink _storageSink;

    public ParquetRestorer(IStorageSink storageSink)
    {
        _storageSink = storageSink;
    }

    public async Task<long> RestoreTableAsync(
        string connectionString,
        string archiveFilePath,
        string targetTable,
        string targetSchema = "dbo",
        CancellationToken ct = default)
    {
        await using var stream = await _storageSink.OpenArchiveAsync(archiveFilePath, ct);
        var result = await ParquetSerializer.DeserializeUntypedAsync(stream, cancellationToken: ct);

        if (result.Data.Count == 0)
        {
            return 0;
        }

        var dt = new DataTable(targetTable);

        // Build DataTable columns from first record
        var firstRow = result.Data[0];
        foreach (var kvp in firstRow)
        {
            Type colType = kvp.Value != null ? kvp.Value.GetType() : typeof(string);
            dt.Columns.Add(kvp.Key, Nullable.GetUnderlyingType(colType) ?? colType);
        }

        // Fill DataTable
        foreach (var dict in result.Data)
        {
            var row = dt.NewRow();
            foreach (var kvp in dict)
            {
                row[kvp.Key] = kvp.Value ?? DBNull.Value;
            }
            dt.Rows.Add(row);
        }

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(ct);

        var pkColumns = await GetPrimaryKeyColumnsAsync(conn, targetSchema, targetTable, ct);
        if (pkColumns.Count == 0)
        {
            await BulkCopyAsync(conn, dt, $"[{targetSchema}].[{targetTable}]", ct);
            return dt.Rows.Count;
        }

        // Stage into a session-scoped temp table and insert only rows not already present (idempotent restore)
        const string stageTable = "#RestoreStage";
        string fullTarget = $"[{targetSchema}].[{targetTable}]";

        await using (var createStageCmd = new SqlCommand($"SELECT TOP 0 * INTO {stageTable} FROM {fullTarget};", conn))
        {
            await createStageCmd.ExecuteNonQueryAsync(ct);
        }

        await BulkCopyAsync(conn, dt, stageTable, ct);

        bool hasIdentity = await TableHasIdentityAsync(conn, targetSchema, targetTable, ct);
        string colList = string.Join(", ", dt.Columns.Cast<DataColumn>().Select(c => $"[{c.ColumnName}]"));
        string selectList = string.Join(", ", dt.Columns.Cast<DataColumn>().Select(c => $"s.[{c.ColumnName}]"));
        string pkMatch = string.Join(" AND ", pkColumns.Select(pk => $"t.[{pk}] = s.[{pk}]"));

        string mergeSql = hasIdentity
            ? $"SET IDENTITY_INSERT {fullTarget} ON;\nINSERT INTO {fullTarget} ({colList})\nSELECT {selectList} FROM {stageTable} s\nWHERE NOT EXISTS (SELECT 1 FROM {fullTarget} t WHERE {pkMatch});\nSET IDENTITY_INSERT {fullTarget} OFF;"
            : $"INSERT INTO {fullTarget} ({colList})\nSELECT {selectList} FROM {stageTable} s\nWHERE NOT EXISTS (SELECT 1 FROM {fullTarget} t WHERE {pkMatch});";

        await using var insertCmd = new SqlCommand(mergeSql, conn) { CommandTimeout = 300 };
        int insertedRows = await insertCmd.ExecuteNonQueryAsync(ct);
        return insertedRows < 0 ? 0 : insertedRows;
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
}
