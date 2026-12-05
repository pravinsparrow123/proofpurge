using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Archiver.Storage;
using Parquet.Serialization;

namespace DataLifecycleEngine.Archiver;

/// <summary>
/// Dialect-aware Parquet-to-database restorer supporting idempotent primary-key deduplication,
/// composite primary keys, schema-drift column intersection, and identity/sequence reseeding.
/// </summary>
public interface IParquetRestorer
{
    event Action<string>? OnWarning;

    Task<long> RestoreTableAsync(
        string connectionString,
        string archiveFilePath,
        string targetTable,
        string schema = "dbo",
        CancellationToken ct = default);
}

public static class ParquetRestoreHelper
{
    public static async Task<DataTable> ReadParquetToDataTableAsync(
        IStorageSink storageSink,
        string archiveFilePath,
        CancellationToken ct = default)
    {
        await using Stream parquetStream = File.Exists(archiveFilePath)
            ? File.OpenRead(archiveFilePath)
            : await storageSink.OpenArchiveAsync(archiveFilePath, ct);

        var untypedResult = await ParquetSerializer.DeserializeUntypedAsync(parquetStream, cancellationToken: ct);
        var dt = new DataTable();

        foreach (var field in untypedResult.Schema.DataFields)
        {
            Type clrType = Nullable.GetUnderlyingType(field.ClrType) ?? field.ClrType;
            if (clrType == typeof(ReadOnlyMemory<char>))
                clrType = typeof(string);
            else if (clrType == typeof(ReadOnlyMemory<byte>))
                clrType = typeof(byte[]);

            dt.Columns.Add(field.Name, clrType);
        }

        foreach (var row in untypedResult.Data)
        {
            var dataRow = dt.NewRow();
            for (int i = 0; i < dt.Columns.Count; i++)
            {
                string colName = dt.Columns[i].ColumnName;
                if (row.TryGetValue(colName, out var val) && val != null)
                {
                    if (val is ReadOnlyMemory<char> charMem)
                        val = charMem.ToString();
                    else if (val is ReadOnlyMemory<byte> byteMem)
                        val = byteMem.ToArray();
                    dataRow[i] = val;
                }
                else
                {
                    dataRow[i] = DBNull.Value;
                }
            }
            dt.Rows.Add(dataRow);
        }

        return dt;
    }

    /// <summary>
    /// Intersects archived Parquet columns with live destination table columns.
    /// Columns dropped from the live table are removed from the DataTable and reported via <paramref name="onWarning"/>.
    /// Newly added nullable/default live columns are simply omitted from the INSERT list.
    /// </summary>
    public static List<string> ReconcileSchemaDrift(
        DataTable dt,
        IReadOnlyCollection<string> liveColumns,
        string fullTableName,
        Action<string>? onWarning = null)
    {
        var liveLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var col in liveColumns)
        {
            liveLookup.TryAdd(col, col);
        }

        var columnsToDrop = new List<string>();
        var matchedColumns = new List<string>();

        foreach (DataColumn col in dt.Columns)
        {
            if (liveLookup.TryGetValue(col.ColumnName, out var canonicalLiveName))
            {
                col.ColumnName = canonicalLiveName;
                matchedColumns.Add(canonicalLiveName);
            }
            else
            {
                columnsToDrop.Add(col.ColumnName);
            }
        }

        foreach (var dropped in columnsToDrop)
        {
            dt.Columns.Remove(dropped);
            onWarning?.Invoke($"Schema drift on {fullTableName}: archived column '{dropped}' no longer exists in live table and will be skipped.");
        }

        if (matchedColumns.Count == 0)
        {
            throw new InvalidOperationException(
                $"No archived Parquet columns match any live column in {fullTableName}.");
        }

        return matchedColumns;
    }

    /// <summary>
    /// Orders rows top-down (parents before children) when a table has a self-referencing FK
    /// (e.g. ParentId -> Id) so parent rows are always inserted before child rows on restore.
    /// </summary>
    public static DataTable SortRowsTopDownForSelfReference(
        DataTable dt,
        string pkColumn,
        string parentFkColumn)
    {
        if (!dt.Columns.Contains(pkColumn) || !dt.Columns.Contains(parentFkColumn) || dt.Rows.Count <= 1)
            return dt;

        var rows = dt.Rows.Cast<DataRow>().ToList();
        var byPk = new Dictionary<string, DataRow>(StringComparer.Ordinal);
        var childrenByParent = new Dictionary<string, List<DataRow>>(StringComparer.Ordinal);

        foreach (var r in rows)
        {
            string pk = r[pkColumn]?.ToString() ?? string.Empty;
            if (!string.IsNullOrEmpty(pk))
                byPk[pk] = r;
        }

        var roots = new List<DataRow>();
        foreach (var r in rows)
        {
            var parentObj = r[parentFkColumn];
            string? parentKey = parentObj == DBNull.Value ? null : parentObj?.ToString();
            if (string.IsNullOrEmpty(parentKey) || !byPk.ContainsKey(parentKey) ||
                string.Equals(parentKey, r[pkColumn]?.ToString(), StringComparison.Ordinal))
            {
                roots.Add(r);
            }
            else
            {
                if (!childrenByParent.TryGetValue(parentKey, out var list))
                {
                    list = new List<DataRow>();
                    childrenByParent[parentKey] = list;
                }
                list.Add(r);
            }
        }

        var sorted = dt.Clone();
        var visited = new HashSet<DataRow>();
        var queue = new Queue<DataRow>(roots);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!visited.Add(current)) continue;
            sorted.ImportRow(current);

            string pk = current[pkColumn]?.ToString() ?? string.Empty;
            if (!string.IsNullOrEmpty(pk) && childrenByParent.TryGetValue(pk, out var kids))
            {
                foreach (var kid in kids)
                    queue.Enqueue(kid);
            }
        }

        // Append any remaining rows (defensive fallback)
        foreach (var r in rows)
        {
            if (visited.Add(r))
                sorted.ImportRow(r);
        }

        return sorted;
    }
}
