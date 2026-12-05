using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Core.Graph;

namespace DataLifecycleEngine.Catalog;

public class TableColumnInfo
{
    public string TableName { get; set; } = string.Empty;
    public string ColumnName { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty;
    public bool IsDateType { get; set; }
}

public record TableHazardWarning(
    string TableName,
    string HazardType,
    string ObjectName,
    string Description
);

public interface ICatalogInspector
{
    Task<List<TableMetadata>> GetTablesAsync(string connectionString, CancellationToken ct = default);
    Task<List<ForeignKeyInfo>> GetForeignKeysAsync(string connectionString, CancellationToken ct = default);
    Task<List<TableColumnInfo>> GetTableColumnsAsync(string connectionString, CancellationToken ct = default);
    Task<long> GetRowCountAsync(string connectionString, string schema, string table, CancellationToken ct = default);
    Task<long> GetCandidateCountAsync(string connectionString, string schema, string table, string dateColumn, string cutoffInterval, string? whereClause, CancellationToken ct = default);
    Task<List<TableHazardWarning>> GetTableHazardsAsync(string connectionString, IEnumerable<string> tableNames, CancellationToken ct = default);
}
