using System;
using System.Collections.Generic;
using System.Data;
using DataLifecycleEngine.Archiver;
using Xunit;

namespace DataLifecycleEngine.Tests;

public class ParquetRestorerTests
{
    [Fact]
    public void Postgres_BuildInsertOnConflictSql_SupportsCompositePrimaryKeysAndOverridingSystemValue()
    {
        string sql = PostgresParquetRestorer.BuildInsertOnConflictSql(
            "public",
            "OrderItems",
            "restore_stage_123",
            new[] { "TenantId", "OrderId", "LineNo", "Amount" },
            new[] { "TenantId", "OrderId", "LineNo" });

        Assert.Contains("INSERT INTO \"public\".\"OrderItems\" (\"TenantId\", \"OrderId\", \"LineNo\", \"Amount\")", sql);
        Assert.Contains("OVERRIDING SYSTEM VALUE", sql);
        Assert.Contains("SELECT \"TenantId\", \"OrderId\", \"LineNo\", \"Amount\" FROM \"restore_stage_123\"", sql);
        Assert.Contains("ON CONFLICT (\"TenantId\", \"OrderId\", \"LineNo\") DO NOTHING;", sql);
    }

    [Fact]
    public void Postgres_BuildSequenceReseedSql_UsesPgGetSerialSequence()
    {
        string sql = PostgresParquetRestorer.BuildSequenceReseedSql("public", "Orders", "Id");

        Assert.Equal(
            "SELECT setval(pg_get_serial_sequence('\"public\".\"Orders\"', 'Id'), COALESCE(MAX(\"Id\"), 1)) FROM \"public\".\"Orders\";",
            sql);
    }

    [Fact]
    public void SqlServer_BuildMergeSql_SupportsCompositePrimaryKeysAndIdentityInsert()
    {
        string sql = SqlServerParquetRestorer.BuildMergeSql(
            "dbo",
            "OrderItems",
            "#RestoreStage",
            new[] { "TenantId", "OrderId", "Amount" },
            new[] { "TenantId", "OrderId" },
            hasIdentity: true);

        Assert.Contains("SET IDENTITY_INSERT [dbo].[OrderItems] ON;", sql);
        Assert.Contains("WHERE NOT EXISTS (SELECT 1 FROM [dbo].[OrderItems] t WHERE t.[TenantId] = s.[TenantId] AND t.[OrderId] = s.[OrderId]);", sql);
        Assert.Contains("SET IDENTITY_INSERT [dbo].[OrderItems] OFF;", sql);
    }

    [Fact]
    public void ReconcileSchemaDrift_DropsMissingColumnsWithWarningAndAllowsNewLiveColumns()
    {
        var dt = new DataTable();
        dt.Columns.Add("Id", typeof(int));
        dt.Columns.Add("LegacyNote", typeof(string));
        dt.Columns.Add("Amount", typeof(decimal));
        dt.Rows.Add(1, "old-col-value", 42.50m);

        var liveColumns = new[] { "Id", "Amount", "NewlyAddedNullableCol" };
        var warnings = new List<string>();

        var matched = ParquetRestoreHelper.ReconcileSchemaDrift(
            dt,
            liveColumns,
            "\"public\".\"Orders\"",
            w => warnings.Add(w));

        Assert.Equal(new[] { "Id", "Amount" }, matched);
        Assert.False(dt.Columns.Contains("LegacyNote"));
        Assert.Single(warnings);
        Assert.Contains("LegacyNote", warnings[0]);
    }

    [Fact]
    public void ReconcileSchemaDrift_ThrowsWhenNoColumnsMatch()
    {
        var dt = new DataTable();
        dt.Columns.Add("CompletelyDifferent", typeof(string));
        dt.Rows.Add("x");

        Assert.Throws<InvalidOperationException>(() =>
            ParquetRestoreHelper.ReconcileSchemaDrift(dt, new[] { "Id", "Name" }, "[dbo].[Orders]"));
    }

    [Fact]
    public void SortRowsTopDownForSelfReference_PlacesParentsBeforeChildren()
    {
        var dt = new DataTable();
        dt.Columns.Add("Id", typeof(int));
        dt.Columns.Add("ParentId", typeof(int));
        dt.Columns.Add("Name", typeof(string));

        // Intentionally add child and grandchild before root
        dt.Rows.Add(3, 2, "Grandchild");
        dt.Rows.Add(2, 1, "Child");
        dt.Rows.Add(1, DBNull.Value, "Root");

        var sorted = ParquetRestoreHelper.SortRowsTopDownForSelfReference(dt, "Id", "ParentId");

        Assert.Equal(3, sorted.Rows.Count);
        Assert.Equal(1, sorted.Rows[0]["Id"]);
        Assert.Equal(2, sorted.Rows[1]["Id"]);
        Assert.Equal(3, sorted.Rows[2]["Id"]);
    }
}
