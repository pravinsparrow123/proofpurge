using System;
using System.Text;
using DataLifecycleEngine.Cli.Commands;
using DataLifecycleEngine.Core.Config;
using DataLifecycleEngine.Core.Graph;
using DataLifecycleEngine.Purger;
using Xunit;

namespace DataLifecycleEngine.Tests;

public class EdgeCaseAndSecurityTests
{
    [Fact]
    public void TopologicalSorter_SelfReferencingFk_DoesNotTriggerCycleErrorAndRecordsRelationship()
    {
        var tables = new[] { "Employees", "Departments" };
        var fks = new[]
        {
            new ForeignKeyInfo
            {
                ConstraintName = "FK_Employees_Manager",
                ChildTable = "Employees",
                ChildColumn = "ManagerId",
                ParentTable = "Employees",
                ParentColumn = "Id",
                HasIndexOnChildColumn = true
            },
            new ForeignKeyInfo
            {
                ConstraintName = "FK_Employees_Dept",
                ChildTable = "Employees",
                ChildColumn = "DeptId",
                ParentTable = "Departments",
                ParentColumn = "Id",
                HasIndexOnChildColumn = true
            }
        };

        var plan = TopologicalSorter.ComputeDeletionOrder(tables, fks);

        Assert.False(plan.HasCycles);
        Assert.Single(plan.SelfReferencingRelationships);
        Assert.Equal(new[] { "Employees", "Departments" }, plan.DeletionOrder);

        var policy = new RetentionPolicy { RootTable = "Departments", DateColumn = "CreatedAt" };
        string deleteSql = AdaptiveCascadePurger.BuildDeleteQuery(
            "Employees",
            policy,
            "[CreatedAt] < @Cutoff",
            1000,
            plan.SelfReferencingRelationships[0]);

        Assert.Contains("AND [Id] NOT IN (SELECT [ManagerId] FROM [dbo].[Employees] WHERE [ManagerId] IS NOT NULL)", deleteSql);
    }

    [Fact]
    public void PolicyLoader_ExpandsEnvVarSecretsAcrossDbAzureAndAudit()
    {
        Environment.SetEnvironmentVariable("PP_TEST_DB", "Server=prod;Database=AppDb;");
        Environment.SetEnvironmentVariable("PP_TEST_AZ", "DefaultEndpointsProtocol=https;AccountName=demo;");
        Environment.SetEnvironmentVariable("PP_TEST_KEY", "super-secret-hmac-key");

        try
        {
            string yaml = """
                version: "1.0"
                target_database:
                  driver: postgres
                  connection_string: "${PP_TEST_DB}"
                storage_sink:
                  type: azure
                  azure_connection_string: "${PP_TEST_AZ}"
                  container: archives
                audit:
                  signing_key: "${PP_TEST_KEY}"
                policies:
                  - name: cleanup
                    root_table: Orders
                    date_column: CreatedAt
                    retention_cutoff: 3y
                    linked_blob_columns:
                      - table: Orders
                        path_column: PdfPath
                        provider: azure
                        container: invoices
                """;

            var config = PolicyLoader.LoadFromString(yaml);

            Assert.Equal("Server=prod;Database=AppDb;", config.TargetDatabase.ConnectionString);
            Assert.Equal("DefaultEndpointsProtocol=https;AccountName=demo;", config.StorageSink.AzureConnectionString);
            Assert.Equal("super-secret-hmac-key", config.Audit.SigningKey);
            Assert.Single(config.Policies[0].LinkedBlobColumns);
            Assert.Equal("PdfPath", config.Policies[0].LinkedBlobColumns[0].PathColumn);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PP_TEST_DB", null);
            Environment.SetEnvironmentVariable("PP_TEST_AZ", null);
            Environment.SetEnvironmentVariable("PP_TEST_KEY", null);
        }
    }

    [Fact]
    public void UiAuthHelper_EnforcesTokenAndBasicAuthForNonLoopbackHosts()
    {
        Assert.True(UiAuthHelper.IsLoopbackHost("127.0.0.1"));
        Assert.True(UiAuthHelper.IsLoopbackHost("localhost"));
        Assert.False(UiAuthHelper.IsLoopbackHost("0.0.0.0"));

        Assert.False(UiAuthHelper.HasConfiguredAuth(null, null, null));
        Assert.True(UiAuthHelper.HasConfiguredAuth("tok-123", null, null));
        Assert.True(UiAuthHelper.HasConfiguredAuth(null, "admin", "pass"));

        Assert.True(UiAuthHelper.IsAuthorized("Bearer tok-123", "tok-123", null, null));
        Assert.False(UiAuthHelper.IsAuthorized("Bearer wrong", "tok-123", null, null));

        string basic = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("admin:secret"));
        Assert.True(UiAuthHelper.IsAuthorized(basic, null, "admin", "secret"));
        Assert.False(UiAuthHelper.IsAuthorized(basic, null, "admin", "wrong"));
    }
}
