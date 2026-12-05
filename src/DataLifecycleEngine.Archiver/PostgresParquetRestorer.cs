using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Archiver.Storage;
using Npgsql;

namespace DataLifecycleEngine.Archiver;

/// <summary>
/// Restores archived Parquet files back into PostgreSQL using a session TEMP TABLE,
/// <see cref="NpgsqlBinaryImporter"/> (COPY FROM STDIN (FORMAT BINARY)),
/// INSERT ... OVERRIDING SYSTEM VALUE ... ON CONFLICT (...) DO NOTHING,
/// composite primary key support, schema-drift reconciliation, and serial/identity sequence reseeding.
/// </summary>
public sealed class PostgresParquetRestorer : IParquetRestorer
{
    private readonly IStorageSink _storageSink;

    public event Action<string>? OnWarning;

    public PostgresParquetRestorer(IStorageSink storageSink)
    {
        _storageSink = storageSink;
    }

    public async Task<long> RestoreTableAsync(
        string connectionString,
        string archiveFilePath,
        string targetTable,
        string schema = "public",
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(schema) || schema.Equals("dbo", StringComparison.OrdinalIgnoreCase))
            schema = "public";

        var dt = await ParquetRestoreHelper.ReadParquetToDataTableAsync(_storageSink, archiveFilePath, ct);
        if (dt.Rows.Count == 0)
            return 0;

        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);

        string fullTarget = $"\"{schema}\".\"{targetTable}\"";
        var liveColumns = await GetLiveColumnsAsync(conn, schema, targetTable, ct);
        if (liveColumns.Count > 0)
        {
            ParquetRestoreHelper.ReconcileSchemaDrift(dt, liveColumns, fullTarget, msg => OnWarning?.Invoke(msg));
        }

        var pkColumns = await GetPrimaryKeyColumnsAsync(conn, schema, targetTable, ct);
        var selfRef = await GetSelfReferencingFkAsync(conn, schema, targetTable, ct);
        if (selfRef != null)
        {
            dt = ParquetRestoreHelper.SortRowsTopDownForSelfReference(dt, selfRef.Value.ParentCol, selfRef.Value.ChildCol);
        }
        var activeColumns = dt.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToList();
        string stageTable = $"restore_stage_{Guid.NewGuid():N}";
        string colList = string.Join(", ", activeColumns.Select(c => $"\"{c}\""));

        await using (var createCmd = new NpgsqlCommand(
            $"CREATE TEMP TABLE \"{stageTable}\" AS SELECT {colList} FROM {fullTarget} LIMIT 0;", conn))
        {
            await createCmd.ExecuteNonQueryAsync(ct);
        }

        try
        {
            await using (var writer = await conn.BeginBinaryImportAsync(
                $"COPY \"{stageTable}\" ({colList}) FROM STDIN (FORMAT BINARY)", ct))
            {
                foreach (DataRow row in dt.Rows)
                {
                    await writer.StartRowAsync(ct);
                    for (int i = 0; i < dt.Columns.Count; i++)
                    {
                        object val = row[i];
                        if (val == DBNull.Value)
                            await writer.WriteNullAsync(ct);
                        else
                            await writer.WriteAsync(val, ct);
                    }
                }
                await writer.CompleteAsync(ct);
            }

            string insertSql = BuildInsertOnConflictSql(schema, targetTable, stageTable, activeColumns, pkColumns);
            await using var insertCmd = new NpgsqlCommand(insertSql, conn) { CommandTimeout = 300 };
            int insertedRows = await insertCmd.ExecuteNonQueryAsync(ct);

            // Reseed any serial/identity sequences bound to primary key columns (or any table column)
            foreach (var pkCol in pkColumns.Count > 0 ? pkColumns : activeColumns.Take(1))
            {
                await using var checkSeq = new NpgsqlCommand(
                    $"SELECT pg_get_serial_sequence('\"{schema}\".\"{targetTable}\"', @col);", conn);
                checkSeq.Parameters.AddWithValue("col", pkCol);
                var seqObj = await checkSeq.ExecuteScalarAsync(ct);
                if (seqObj != null && seqObj != DBNull.Value && !string.IsNullOrWhiteSpace(seqObj.ToString()))
                {
                    string reseedSql = BuildSequenceReseedSql(schema, targetTable, pkCol);
                    await using var reseedCmd = new NpgsqlCommand(reseedSql, conn);
                    await reseedCmd.ExecuteNonQueryAsync(ct);
                }
            }

            return insertedRows < 0 ? 0 : insertedRows;
        }
        finally
        {
            await using var dropCmd = new NpgsqlCommand($"DROP TABLE IF EXISTS \"{stageTable}\";", conn);
            await dropCmd.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    public static string BuildInsertOnConflictSql(
        string schema,
        string targetTable,
        string stageTable,
        IReadOnlyList<string> columns,
        IReadOnlyList<string> pkColumns)
    {
        string fullTarget = $"\"{schema}\".\"{targetTable}\"";
        string colList = string.Join(", ", columns.Select(c => $"\"{c}\""));
        string baseInsert = $"INSERT INTO {fullTarget} ({colList})\nOVERRIDING SYSTEM VALUE\nSELECT {colList} FROM \"{stageTable}\"";

        if (pkColumns.Count == 0)
            return baseInsert + ";";

        string pkList = string.Join(", ", pkColumns.Select(pk => $"\"{pk}\""));
        return $"{baseInsert}\nON CONFLICT ({pkList}) DO NOTHING;";
    }

    public static string BuildSequenceReseedSql(string schema, string targetTable, string pkColumn)
    {
        return $"SELECT setval(pg_get_serial_sequence('\"{schema}\".\"{targetTable}\"', '{pkColumn}'), COALESCE(MAX(\"{pkColumn}\"), 1)) FROM \"{schema}\".\"{targetTable}\";";
    }

    private static async Task<List<string>> GetLiveColumnsAsync(
        NpgsqlConnection conn,
        string schema,
        string table,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT column_name
            FROM information_schema.columns
            WHERE table_schema = @schema AND table_name = @table
            ORDER BY ordinal_position;";

        var cols = new List<string>();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("schema", schema);
        cmd.Parameters.AddWithValue("table", table);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            cols.Add(reader.GetString(0));
        }
        return cols;
    }

    private static async Task<List<string>> GetPrimaryKeyColumnsAsync(
        NpgsqlConnection conn,
        string schema,
        string table,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT a.attname
            FROM pg_index i
            JOIN pg_class c ON c.oid = i.indrelid
            JOIN pg_namespace n ON n.oid = c.relnamespace
            JOIN LATERAL unnest(i.indkey) WITH ORDINALITY AS k(attnum, ord) ON true
            JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum = k.attnum
            WHERE i.indisprimary
              AND n.nspname = @schema
              AND c.relname = @table
            ORDER BY k.ord;";

        var cols = new List<string>();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("schema", schema);
        cmd.Parameters.AddWithValue("table", table);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            cols.Add(reader.GetString(0));
        }
        return cols;
    }

    private static async Task<(string ChildCol, string ParentCol)?> GetSelfReferencingFkAsync(
        NpgsqlConnection conn,
        string schema,
        string table,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT pa.attname AS ChildCol, ra.attname AS ParentCol
            FROM pg_constraint con
            JOIN pg_class c ON c.oid = con.conrelid
            JOIN pg_namespace n ON n.oid = c.relnamespace
            JOIN pg_attribute pa ON pa.attrelid = c.oid AND pa.attnum = con.conkey[1]
            JOIN pg_attribute ra ON ra.attrelid = c.oid AND ra.attnum = con.confkey[1]
            WHERE con.contype = 'f'
              AND con.conrelid = con.confrelid
              AND n.nspname = @schema
              AND c.relname = @table
            LIMIT 1;";

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("schema", schema);
        cmd.Parameters.AddWithValue("table", table);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return (reader.GetString(0), reader.GetString(1));
        }
        return null;
    }
}
