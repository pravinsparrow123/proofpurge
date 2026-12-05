using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.Archiver;
using DataLifecycleEngine.Archiver.Storage;
using DataLifecycleEngine.Audit;
using DataLifecycleEngine.Audit.Cryptography;
using DataLifecycleEngine.Audit.Generators;
using DataLifecycleEngine.BlobStorage;
using DataLifecycleEngine.Catalog;
using DataLifecycleEngine.Core;
using DataLifecycleEngine.Core.Config;
using DataLifecycleEngine.Core.Graph;
using DataLifecycleEngine.Purger;
using Microsoft.Data.SqlClient;
using Spectre.Console;
using Spectre.Console.Cli;

namespace DataLifecycleEngine.Cli.Commands;

public class UiCommandSettings : CommandSettings
{
    [CommandOption("-c|--config <PATH>")]
    [Description("Path to retention-policy YAML configuration file.")]
    public string ConfigPath { get; set; } = "configs/retention-policy.example.yaml";

    [CommandOption("-p|--port <PORT>")]
    [Description("Local HTTP port for the ProofPurge Web Cockpit.")]
    public int Port { get; set; } = 5050;

    [CommandOption("--host <HOST>")]
    [Description("Bind host address (default: 127.0.0.1). Non-loopback hosts like 0.0.0.0 require PROOFPURGE_UI_TOKEN or Basic Auth.")]
    public string Host { get; set; } = "127.0.0.1";

    [CommandOption("--open")]
    [Description("Automatically open the Web Cockpit in your default browser.")]
    public bool OpenBrowser { get; set; }
}

public static class UiAuthHelper
{
    public static bool IsLoopbackHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return true;
        string h = host.Trim().ToLowerInvariant();
        return h is "127.0.0.1" or "localhost" or "::1" or "[::1]";
    }

    public static bool HasConfiguredAuth(string? token, string? user, string? pass) =>
        !string.IsNullOrWhiteSpace(token) ||
        (!string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(pass));

    public static bool IsAuthorized(string? authorizationHeader, string? expectedToken, string? expectedUser, string? expectedPass)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader)) return false;

        if (!string.IsNullOrWhiteSpace(expectedToken) &&
            authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            string provided = authorizationHeader["Bearer ".Length..].Trim();
            return FixedEquals(provided, expectedToken);
        }

        if (!string.IsNullOrWhiteSpace(expectedUser) &&
            !string.IsNullOrWhiteSpace(expectedPass) &&
            authorizationHeader.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                string encoded = authorizationHeader["Basic ".Length..].Trim();
                string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
                int sep = decoded.IndexOf(':');
                if (sep <= 0) return false;
                string u = decoded[..sep];
                string p = decoded[(sep + 1)..];
                return FixedEquals(u, expectedUser) && FixedEquals(p, expectedPass);
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    private static bool FixedEquals(string a, string b)
    {
        byte[] ba = Encoding.UTF8.GetBytes(a);
        byte[] bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}

public class UiCommand : AsyncCommand<UiCommandSettings>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private sealed class PurgeJobStatus
    {
        public string JobId { get; set; } = string.Empty;
        public string PolicyName { get; set; } = string.Empty;
        public string Status { get; set; } = "IDLE"; // IDLE | RUNNING | COMPLETED | FAILED
        public bool IsDryRun { get; set; }
        public bool AutoArchived { get; set; }
        public string PhaseLabel { get; set; } = string.Empty;
        public string CurrentTable { get; set; } = string.Empty;
        public long TotalRowsPurged { get; set; }
        public double LogSpacePercent { get; set; }
        public double TotalDurationSeconds { get; set; }
        public bool CompletedSuccessfully { get; set; }
        public string? ErrorMessage { get; set; }
        public List<object> Tables { get; set; } = new();
    }

    private sealed class CockpitState
    {
        public RetentionConfiguration Config { get; set; } = new();
        public int ActivePolicyIndex { get; set; } = 0;
        public PurgeRunResult? LastPurgeResult { get; set; }
        public PurgeJobStatus? ActiveJob { get; set; }
        public object JobLock { get; } = new();
    }

    public override async Task<int> ExecuteAsync(CommandContext context, UiCommandSettings settings, CancellationToken cancellationToken)
    {
        if (!File.Exists(settings.ConfigPath))
        {
            if (string.Equals(settings.ConfigPath, "configs/retention-policy.example.yaml", StringComparison.OrdinalIgnoreCase))
            {
                settings.ConfigPath = "retention-policy.yaml";
            }

            if (!File.Exists(settings.ConfigPath))
            {
                var starter = new RetentionConfiguration
                {
                    Policies = new List<RetentionPolicy>
                    {
                        new()
                        {
                            Name = "default_policy",
                            RootTable = "Accounts",
                            DateColumn = "LastActivityDate",
                            RetentionCutoff = "3y",
                            WhereClause = "Status = 'CLOSED'",
                            Action = "archive_and_purge"
                        }
                    }
                };
                string? dir = Path.GetDirectoryName(Path.GetFullPath(settings.ConfigPath));
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                PolicyLoader.SaveToFile(settings.ConfigPath, starter);
                AnsiConsole.MarkupLine($"[yellow]Created starter configuration at '{settings.ConfigPath}'. Configure your DB in the Web Cockpit.[/]");
            }
        }

        string host = string.IsNullOrWhiteSpace(settings.Host) ? "127.0.0.1" : settings.Host.Trim();
        bool requireAuth = !UiAuthHelper.IsLoopbackHost(host);
        var startupLicense = DataLifecycleEngine.Core.Licensing.LicenseGuard.ValidateActiveLicense();
        var startupEntitlements = DataLifecycleEngine.Core.Licensing.PlanEntitlements.FromValidation(startupLicense);
        if (requireAuth && !startupEntitlements.AllowRemoteUiHost)
        {
            AnsiConsole.MarkupLine($"[red]Plan Restriction ({startupEntitlements.DisplayName}):[/] Binding non-loopback host '{Markup.Escape(host)}' requires an Enterprise license.");
            return 1;
        }
        string? uiToken = Environment.GetEnvironmentVariable("PROOFPURGE_UI_TOKEN");
        string? uiUser = Environment.GetEnvironmentVariable("PROOFPURGE_UI_USER");
        string? uiPass = Environment.GetEnvironmentVariable("PROOFPURGE_UI_PASS");

        if (requireAuth && !UiAuthHelper.HasConfiguredAuth(uiToken, uiUser, uiPass))
        {
            AnsiConsole.MarkupLine("[red]Security Error:[/] Binding non-loopback host '{0}' requires PROOFPURGE_UI_TOKEN or PROOFPURGE_UI_USER + PROOFPURGE_UI_PASS.", Markup.Escape(host));
            return 1;
        }

        var state = new CockpitState
        {
            Config = PolicyLoader.LoadFromFile(settings.ConfigPath)
        };
        string listenerHost = host is "0.0.0.0" or "*" ? "+" : host;
        string url = $"http://{listenerHost}:{settings.Port}/";
        string displayUrl = host is "0.0.0.0" or "*" or "+" ? $"http://0.0.0.0:{settings.Port}/" : url;

        using var listener = new HttpListener();
        listener.Prefixes.Add(url);
        listener.Start();

        AnsiConsole.MarkupLine($"[bold green]ProofPurge Web Cockpit running at[/] [bold cyan]{displayUrl}[/]" + (requireAuth ? " [yellow](Auth Enabled)[/]" : " [grey](Loopback Only)[/]"));
        AnsiConsole.MarkupLine("[grey]Press Ctrl+C to stop the server.[/]");

        if (settings.OpenBrowser)
        {
            TryOpenBrowser(displayUrl);
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        while (!cts.Token.IsCancellationRequested)
        {
            HttpListenerContext ctx;
            try
            {
                ctx = await listener.GetContextAsync().WaitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (HttpListenerException)
            {
                break;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    if (requireAuth && !UiAuthHelper.IsAuthorized(ctx.Request.Headers["Authorization"], uiToken, uiUser, uiPass))
                    {
                        ctx.Response.StatusCode = 401;
                        ctx.Response.Headers["WWW-Authenticate"] = "Basic realm=\"ProofPurge Cockpit\", Bearer";
                        await WriteJsonAsync(ctx.Response, 401, new { error = "Unauthorized. Provide Bearer PROOFPURGE_UI_TOKEN or HTTP Basic Auth." });
                        return;
                    }
                    await HandleRequestAsync(ctx, settings.ConfigPath, state, cts.Token);
                }
                catch (Exception ex)
                {
                    await WriteJsonAsync(ctx.Response, 500, new { error = ex.Message });
                }
            }, cts.Token);
        }

        listener.Stop();
        return 0;
    }

    private static async Task HandleRequestAsync(
        HttpListenerContext ctx,
        string configPath,
        CockpitState state,
        CancellationToken ct)
    {
        var config = state.Config;
        string path = ctx.Request.Url?.AbsolutePath ?? "/";
        string method = ctx.Request.HttpMethod;
        if (config.Policies.Count == 0) config.Policies.Add(new RetentionPolicy { Name = "default_policy" });
        state.ActivePolicyIndex = Math.Clamp(state.ActivePolicyIndex, 0, config.Policies.Count - 1);
        var policy = config.Policies[state.ActivePolicyIndex];

        if (method == "GET" && path == "/api/health")
        {
            await WriteJsonAsync(ctx.Response, 200, new { status = "ok" });
            return;
        }

        if (method == "GET" && path == "/")
        {
            byte[] bytes = Encoding.UTF8.GetBytes(CockpitHtml.Html);
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = "text/html; charset=utf-8";
            await ctx.Response.OutputStream.WriteAsync(bytes, ct);
            ctx.Response.Close();
            return;
        }

        if (method == "GET" && (path == "/landing" || path == "/landing/assets/hero-bg.jpg" || path == "/assets/hero-bg.jpg"))
        {
            bool isAsset = path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase);
            string relPath = isAsset ? Path.Combine("landing", "assets", "hero-bg.jpg") : Path.Combine("landing", "index.html");
            string filePath = Path.Combine(AppContext.BaseDirectory, relPath);
            if (!File.Exists(filePath))
                filePath = Path.Combine(Directory.GetCurrentDirectory(), relPath);
            if (File.Exists(filePath))
            {
                byte[] bytes = await File.ReadAllBytesAsync(filePath, ct);
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = isAsset ? "image/jpeg" : "text/html; charset=utf-8";
                await ctx.Response.OutputStream.WriteAsync(bytes, ct);
                ctx.Response.Close();
                return;
            }
        }

        if (method == "GET" && path == "/api/license/status")
        {
            var lic = DataLifecycleEngine.Core.Licensing.LicenseGuard.ValidateActiveLicense();
            var ent = DataLifecycleEngine.Core.Licensing.PlanEntitlements.FromValidation(lic);
            int? daysRemaining = lic.ExpiresAtUtc.HasValue
                ? Math.Max(0, (int)Math.Ceiling((lic.ExpiresAtUtc.Value - DateTime.UtcNow).TotalDays))
                : null;
            await WriteJsonAsync(ctx.Response, 200, new
            {
                lic.IsValid,
                lic.IsLicensed,
                lic.IsGracePeriod,
                lic.Plan,
                displayName = ent.DisplayName,
                lic.Organization,
                lic.LicenseId,
                expiresAtUtc = lic.ExpiresAtUtc?.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
                daysRemaining,
                lic.Message,
                entitlements = new
                {
                    ent.MaxPolicies,
                    ent.MaxRowsPerLivePurge,
                    ent.AllowAzureBlobStorage,
                    ent.AllowLinkedBlobColumns,
                    ent.AllowRemoteUiHost,
                    ent.UnwatermarkedPdfCertificate
                }
            });
            return;
        }

        if (method == "POST" && path == "/api/license/login")
        {
            string? token = null;
            try
            {
                using var doc = await ReadJsonBodyAsync(ctx.Request, ct);
                token = doc.RootElement.TryGetProperty("token", out var tk) ? tk.GetString()?.Trim() : null;
            }
            catch
            {
                await WriteJsonAsync(ctx.Response, 400, new { message = "Invalid JSON request body." });
                return;
            }

            var lic = string.IsNullOrWhiteSpace(token)
                ? new DataLifecycleEngine.Core.Licensing.LicenseValidationResult
                {
                    IsValid = true,
                    IsLicensed = false,
                    Plan = "community",
                    Organization = "Community / Evaluation",
                    LicenseId = "UNLICENSED",
                    Message = "Running in Community / Evaluation mode."
                }
                : DataLifecycleEngine.Core.Licensing.LicenseGuard.ValidateToken(
                    token,
                    DataLifecycleEngine.Core.Licensing.LicenseGuard.DefaultPublicKeyPem,
                    DateTime.UtcNow);
            var ent = DataLifecycleEngine.Core.Licensing.PlanEntitlements.FromValidation(lic);
            int? daysRemaining = lic.ExpiresAtUtc.HasValue
                ? Math.Max(0, (int)Math.Ceiling((lic.ExpiresAtUtc.Value - DateTime.UtcNow).TotalDays))
                : null;

            string maskedToken = string.IsNullOrWhiteSpace(token)
                ? "UNLICENSED"
                : (token.Length > 18 ? $"{token[..10]}...{token[^6..]}" : token);

            await WriteJsonAsync(ctx.Response, lic.IsValid ? 200 : 401, new
            {
                lic.IsValid,
                lic.IsLicensed,
                lic.IsGracePeriod,
                lic.Plan,
                displayName = ent.DisplayName,
                lic.Organization,
                lic.LicenseId,
                expiresAtUtc = lic.ExpiresAtUtc?.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
                daysRemaining,
                maskedToken,
                lic.Message,
                entitlements = new
                {
                    ent.MaxPolicies,
                    ent.MaxRowsPerLivePurge,
                    ent.AllowAzureBlobStorage,
                    ent.AllowLinkedBlobColumns,
                    ent.AllowRemoteUiHost,
                    ent.UnwatermarkedPdfCertificate
                }
            });
            return;
        }

        if (method == "GET" && path == "/api/status")
        {
            var license = DataLifecycleEngine.Core.Licensing.LicenseGuard.ValidateActiveLicense();
            var vitalsMonitor = CreateVitalsMonitor(config.TargetDatabase.Driver);
            var vitals = await vitalsMonitor.GetVitalsAsync(config.TargetDatabase.ConnectionString, ct);
            await WriteJsonAsync(ctx.Response, 200, new
            {
                driver = config.TargetDatabase.Driver,
                activePolicyIndex = state.ActivePolicyIndex,
                policies = config.Policies.Select((p, i) => new
                {
                    index = i,
                    name = p.Name,
                    rootTable = p.RootTable,
                    dateColumn = p.DateColumn,
                    retentionCutoff = p.RetentionCutoff,
                    whereClause = p.WhereClause ?? string.Empty
                }).ToList(),
                policyName = policy.Name,
                rootTable = policy.RootTable,
                dateColumn = policy.DateColumn,
                retentionCutoff = policy.RetentionCutoff,
                whereClause = policy.WhereClause ?? string.Empty,
                maxBatchSize = config.SafetyThresholds.MaxBatchSize,
                maxLogPercent = config.SafetyThresholds.MaxTransactionLogPercent,
                license = new { license.IsValid, license.IsLicensed, license.IsGracePeriod, license.Plan, license.Organization, license.LicenseId, license.Message },
                vitals
            });
            return;
        }

        if (method == "POST" && path == "/api/policy/select")
        {
            using var doc = await ReadJsonBodyAsync(ctx.Request, ct);
            int idx = doc.RootElement.GetProperty("index").GetInt32();
            state.ActivePolicyIndex = Math.Clamp(idx, 0, config.Policies.Count - 1);
            await WriteJsonAsync(ctx.Response, 200, new { activePolicyIndex = state.ActivePolicyIndex });
            return;
        }

        if (method == "POST" && path == "/api/policy/add")
        {
            var lic = DataLifecycleEngine.Core.Licensing.LicenseGuard.ValidateActiveLicense();
            var ent = DataLifecycleEngine.Core.Licensing.PlanEntitlements.FromValidation(lic);
            if (config.Policies.Count >= ent.MaxPolicies)
            {
                await WriteJsonAsync(ctx.Response, 403, new
                {
                    error = $"Plan '{ent.DisplayName}' allows at most {ent.MaxPolicies} policy/policies. Upgrade to Pro or Enterprise to add more."
                });
                return;
            }

            var newPolicy = new RetentionPolicy
            {
                Name = $"policy_{config.Policies.Count + 1}",
                RootTable = policy.RootTable,
                DateColumn = policy.DateColumn,
                RetentionCutoff = "1y",
                WhereClause = string.Empty,
                Action = "archive_and_purge"
            };
            config.Policies.Add(newPolicy);
            state.ActivePolicyIndex = config.Policies.Count - 1;
            PolicyLoader.SaveToFile(configPath, config);
            await WriteJsonAsync(ctx.Response, 200, new { activePolicyIndex = state.ActivePolicyIndex, name = newPolicy.Name });
            return;
        }

        if (method == "POST" && path == "/api/policy/delete")
        {
            if (config.Policies.Count <= 1)
            {
                await WriteJsonAsync(ctx.Response, 400, new { error = "At least one retention policy is required." });
                return;
            }
            using var doc = await ReadJsonBodyAsync(ctx.Request, ct);
            int idx = doc.RootElement.GetProperty("index").GetInt32();
            if (idx >= 0 && idx < config.Policies.Count)
            {
                config.Policies.RemoveAt(idx);
                state.ActivePolicyIndex = Math.Clamp(state.ActivePolicyIndex, 0, config.Policies.Count - 1);
                PolicyLoader.SaveToFile(configPath, config);
            }
            await WriteJsonAsync(ctx.Response, 200, new { activePolicyIndex = state.ActivePolicyIndex });
            return;
        }

        if (method == "GET" && path == "/api/config")
        {
            await WriteJsonAsync(ctx.Response, 200, new
            {
                driver = config.TargetDatabase.Driver,
                connectionString = config.TargetDatabase.ConnectionString,
                storageType = config.StorageSink.Type,
                localPath = config.StorageSink.LocalPath,
                maxBatchSize = config.SafetyThresholds.MaxBatchSize,
                maxLogPercent = config.SafetyThresholds.MaxTransactionLogPercent,
                policyName = policy.Name,
                rootTable = policy.RootTable,
                dateColumn = policy.DateColumn,
                retentionCutoff = policy.RetentionCutoff,
                whereClause = policy.WhereClause ?? string.Empty,
                action = policy.Action
            });
            return;
        }

        if (method == "POST" && path == "/api/schema")
        {
            using var doc = await ReadJsonBodyAsync(ctx.Request, ct);
            string driver = doc.RootElement.TryGetProperty("driver", out var d) && !string.IsNullOrWhiteSpace(d.GetString())
                ? d.GetString()!
                : config.TargetDatabase.Driver;
            string connStr = doc.RootElement.TryGetProperty("connectionString", out var cs) && !string.IsNullOrWhiteSpace(cs.GetString())
                ? cs.GetString()!
                : config.TargetDatabase.ConnectionString;

            var inspector = CreateInspector(driver);
            var tables = await inspector.GetTablesAsync(connStr, ct);
            var columns = await inspector.GetTableColumnsAsync(connStr, ct);
            var fks = await inspector.GetForeignKeysAsync(connStr, ct);

            var columnsByTable = columns
                .GroupBy(c => c.TableName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(c => new { c.ColumnName, c.DataType, c.IsDateType }).ToList(),
                    StringComparer.OrdinalIgnoreCase);

            await WriteJsonAsync(ctx.Response, 200, new
            {
                tables = tables.Select(t => t.TableName).OrderBy(n => n).ToList(),
                columnsByTable,
                foreignKeys = fks.Select(f => new { f.ChildTable, f.ChildColumn, f.ParentTable, f.ParentColumn }).ToList()
            });
            return;
        }

        if (method == "POST" && path == "/api/config")
        {
            using var doc = await ReadJsonBodyAsync(ctx.Request, ct);
            var root = doc.RootElement;

            if (root.TryGetProperty("driver", out var d)) config.TargetDatabase.Driver = d.GetString() ?? config.TargetDatabase.Driver;
            if (root.TryGetProperty("connectionString", out var cs) && !string.IsNullOrWhiteSpace(cs.GetString()))
                config.TargetDatabase.ConnectionString = cs.GetString()!;
            if (root.TryGetProperty("localPath", out var lp) && !string.IsNullOrWhiteSpace(lp.GetString()))
                config.StorageSink.LocalPath = lp.GetString()!;
            if (root.TryGetProperty("maxBatchSize", out var mb) && mb.TryGetInt32(out int batch))
                config.SafetyThresholds.MaxBatchSize = Math.Clamp(batch, 100, 50000);
            if (root.TryGetProperty("maxLogPercent", out var ml) && ml.TryGetDouble(out double logPct))
                config.SafetyThresholds.MaxTransactionLogPercent = Math.Clamp(logPct, 10.0, 95.0);

            if (root.TryGetProperty("policyName", out var pn) && !string.IsNullOrWhiteSpace(pn.GetString()))
                policy.Name = pn.GetString()!;
            if (root.TryGetProperty("rootTable", out var rt) && !string.IsNullOrWhiteSpace(rt.GetString()))
                policy.RootTable = rt.GetString()!;
            if (root.TryGetProperty("dateColumn", out var dc) && !string.IsNullOrWhiteSpace(dc.GetString()))
                policy.DateColumn = dc.GetString()!;
            if (root.TryGetProperty("retentionCutoff", out var rc) && !string.IsNullOrWhiteSpace(rc.GetString()))
                policy.RetentionCutoff = rc.GetString()!;
            if (root.TryGetProperty("whereClause", out var wc))
                policy.WhereClause = wc.GetString() ?? string.Empty;

            // Auto-sync cascade_children from live foreign keys for the chosen rootTable
            try
            {
                var inspector = CreateInspector(config.TargetDatabase.Driver);
                var fks = await inspector.GetForeignKeysAsync(config.TargetDatabase.ConnectionString, ct);
                var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { policy.RootTable };
                policy.CascadeChildren = BuildCascadeChildren(policy.RootTable, fks, visited);
            }
            catch
            {
                // Keep existing cascade_children if DB is temporarily unreachable
            }

            PolicyLoader.SaveToFile(configPath, config);
            await WriteJsonAsync(ctx.Response, 200, new { saved = true, message = "Retention rules saved successfully." });
            return;
        }

        if (method == "POST" && path == "/api/scan")
        {
            var inspector = CreateInspector(config.TargetDatabase.Driver);
            var tables = await inspector.GetTablesAsync(config.TargetDatabase.ConnectionString, ct);
            var fks = await inspector.GetForeignKeysAsync(config.TargetDatabase.ConnectionString, ct);
            var involvedTables = CollectInvolvedTables(policy);
            var plan = TopologicalSorter.ComputeDeletionOrder(involvedTables, fks);

            DateTime cutoffDate = DateHelper.CalculateCutoffDate(policy.RetentionCutoff);
            string rootWhere = $"[{policy.DateColumn}] < @Cutoff";
            if (!string.IsNullOrWhiteSpace(policy.WhereClause))
                rootWhere += $" AND ({policy.WhereClause})";

            var tableRows = new List<object>();
            foreach (var tblName in plan.DeletionOrder)
            {
                var meta = tables.FirstOrDefault(t => string.Equals(t.TableName, tblName, StringComparison.OrdinalIgnoreCase));
                string countSql = AdaptiveCascadePurger.BuildDryRunCountQuery(tblName, policy, rootWhere);
                await using var conn = new SqlConnection(config.TargetDatabase.ConnectionString);
                await conn.OpenAsync(ct);
                await using var cmd = new SqlCommand(countSql, conn);
                cmd.Parameters.Add(new SqlParameter("@Cutoff", SqlDbType.DateTime2) { Value = cutoffDate });
                long candidateCount = Convert.ToInt64(await cmd.ExecuteScalarAsync(ct) ?? 0);

                tableRows.Add(new
                {
                    name = tblName,
                    estimatedRows = meta?.EstimatedRowCount ?? 0,
                    sizeMb = Math.Round((meta?.TotalSizeBytes ?? 0) / (1024.0 * 1024.0), 2),
                    candidateRows = candidateCount
                });
            }

            var hazards = await inspector.GetTableHazardsAsync(config.TargetDatabase.ConnectionString, involvedTables, ct);
            var combinedWarnings = plan.MissingIndexWarnings
                .Concat(hazards.Select(h => $"[{h.HazardType}] {h.Description}"))
                .ToList();

            await WriteJsonAsync(ctx.Response, 200, new
            {
                deletionOrder = plan.DeletionOrder,
                tables = tableRows,
                warnings = combinedWarnings,
                hazardWarnings = hazards
            });
            return;
        }

        if (method == "GET" && path == "/api/archives")
        {
            string policyArchiveDir = Path.Combine(config.StorageSink.LocalPath, policy.Name);
            var items = new List<object>();

            // Build Parent -> Child restore hierarchy metadata
            var parentMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            void MapParents(string parent, IEnumerable<CascadeChild> children)
            {
                foreach (var c in children)
                {
                    parentMap[c.Table] = parent;
                    if (c.Children.Count > 0) MapParents(c.Table, c.Children);
                }
            }
            MapParents(policy.RootTable, policy.CascadeChildren);

            var orderIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var inspector = CreateInspector(config.TargetDatabase.Driver);
                var fks = await inspector.GetForeignKeysAsync(config.TargetDatabase.ConnectionString, ct);
                var plan = TopologicalSorter.ComputeDeletionOrder(CollectInvolvedTables(policy), fks);
                var restoreOrder = plan.DeletionOrder.AsEnumerable().Reverse().ToList();
                for (int i = 0; i < restoreOrder.Count; i++)
                {
                    orderIndex[restoreOrder[i]] = i + 1;
                }
            }
            catch
            {
                // Fallback ordering if DB is unreachable
            }

            if (Directory.Exists(policyArchiveDir))
            {
                var fileEntries = Directory.GetFiles(policyArchiveDir, "*.parquet")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Select(fi =>
                    {
                        string tableName = Path.GetFileNameWithoutExtension(fi.Name).Split('_')[0];
                        bool isRoot = string.Equals(tableName, policy.RootTable, StringComparison.OrdinalIgnoreCase);
                        parentMap.TryGetValue(tableName, out string? parentTable);
                        int step = orderIndex.TryGetValue(tableName, out int s) ? s : (isRoot ? 1 : 99);
                        string hierarchyLabel = isRoot
                            ? "Root Parent"
                            : !string.IsNullOrEmpty(parentTable) ? $"Child of {parentTable}" : "Child Table";

                        return new
                        {
                            tableName,
                            fileName = fi.Name,
                            fullPath = fi.FullName,
                            sizeKb = Math.Round(fi.Length / 1024.0, 1),
                            createdUtc = fi.LastWriteTimeUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
                            restoreStep = step,
                            hierarchyLabel,
                            isRoot
                        };
                    })
                    .OrderBy(x => x.restoreStep)
                    .ThenBy(x => x.tableName)
                    .ToList();

                items.AddRange(fileEntries);
            }

            await WriteJsonAsync(ctx.Response, 200, new { archives = items });
            return;
        }

        if (method == "POST" && path == "/api/archive")
        {
            var inspector = CreateInspector(config.TargetDatabase.Driver);
            var fks = await inspector.GetForeignKeysAsync(config.TargetDatabase.ConnectionString, ct);
            var plan = TopologicalSorter.ComputeDeletionOrder(CollectInvolvedTables(policy), fks);
            var sink = StorageSinkFactory.CreateSink(config.StorageSink);
            var archiver = new CascadeArchiver(new ParquetArchiver(sink));

            var archives = await archiver.ArchivePolicyCascadeAsync(config.TargetDatabase.ConnectionString, policy, plan, ct);
            if (policy.LinkedBlobColumns.Count > 0)
            {
                await DataLifecycleEngine.Cli.Helpers.LinkedBlobDbHelper.ArchiveLinkedBlobsForPolicyAsync(config, policy, ct);
            }
            await WriteJsonAsync(ctx.Response, 200, new
            {
                archives = archives.Select(a => new
                {
                    a.TableName,
                    a.RowCount,
                    a.CompressionRatio,
                    fileName = Path.GetFileName(a.StorageLocation),
                    fullPath = a.StorageLocation,
                    a.Sha256Checksum
                })
            });
            return;
        }

        if (method == "POST" && path == "/api/restore")
        {
            using var doc = await ReadJsonBodyAsync(ctx.Request, ct);
            string filePath = doc.RootElement.GetProperty("filePath").GetString() ?? string.Empty;
            string tableName = doc.RootElement.GetProperty("tableName").GetString() ?? string.Empty;
            string defaultSchema = config.TargetDatabase.Driver.Equals("postgres", StringComparison.OrdinalIgnoreCase) ||
                                   config.TargetDatabase.Driver.Equals("postgresql", StringComparison.OrdinalIgnoreCase) ||
                                   config.TargetDatabase.Driver.Equals("npgsql", StringComparison.OrdinalIgnoreCase)
                ? "public"
                : "dbo";
            string schema = doc.RootElement.TryGetProperty("schema", out var sc) && !string.IsNullOrWhiteSpace(sc.GetString())
                ? sc.GetString()!
                : defaultSchema;

            if (!File.Exists(filePath))
            {
                await WriteJsonAsync(ctx.Response, 404, new { error = $"Archive file not found: {filePath}" });
                return;
            }

            var sink = StorageSinkFactory.CreateSink(config.StorageSink);
            var restorer = new ParquetRestorer(sink, config.TargetDatabase.Driver);
            var warnings = new List<string>();
            restorer.OnWarning += w => warnings.Add(w);
            long restoredCount = await restorer.RestoreTableAsync(config.TargetDatabase.ConnectionString, filePath, tableName, schema, ct);
            await DataLifecycleEngine.Cli.Helpers.LinkedBlobDbHelper.RestoreLinkedBlobsForTableAsync(config, tableName, ct);

            await WriteJsonAsync(ctx.Response, 200, new
            {
                tableName,
                schema,
                restoredCount,
                warnings,
                fileName = Path.GetFileName(filePath)
            });
            return;
        }

        if (method == "POST" && path == "/api/restore-all")
        {
            var inspector = CreateInspector(config.TargetDatabase.Driver);
            var fks = await inspector.GetForeignKeysAsync(config.TargetDatabase.ConnectionString, ct);
            var plan = TopologicalSorter.ComputeDeletionOrder(CollectInvolvedTables(policy), fks);

            // Restore in strict reverse deletion order: Root -> Parents -> Leaves
            var restoreOrder = plan.DeletionOrder.AsEnumerable().Reverse().ToList();
            string policyArchiveDir = Path.Combine(config.StorageSink.LocalPath, policy.Name);
            var sink = StorageSinkFactory.CreateSink(config.StorageSink);
            var restorer = new ParquetRestorer(sink, config.TargetDatabase.Driver);
            string defaultSchema = config.TargetDatabase.Driver.Equals("postgres", StringComparison.OrdinalIgnoreCase) ||
                                   config.TargetDatabase.Driver.Equals("postgresql", StringComparison.OrdinalIgnoreCase) ||
                                   config.TargetDatabase.Driver.Equals("npgsql", StringComparison.OrdinalIgnoreCase)
                ? "public"
                : "dbo";

            var results = new List<object>();
            long totalRestored = 0;

            if (Directory.Exists(policyArchiveDir))
            {
                var latestByTable = Directory.GetFiles(policyArchiveDir, "*.parquet")
                    .Select(f => new FileInfo(f))
                    .GroupBy(fi => Path.GetFileNameWithoutExtension(fi.Name).Split('_')[0], StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(fi => fi.LastWriteTimeUtc).First(), StringComparer.OrdinalIgnoreCase);

                foreach (var tbl in restoreOrder)
                {
                    if (!latestByTable.TryGetValue(tbl, out var fi)) continue;
                    long count = await restorer.RestoreTableAsync(config.TargetDatabase.ConnectionString, fi.FullName, tbl, defaultSchema, ct);
                    await DataLifecycleEngine.Cli.Helpers.LinkedBlobDbHelper.RestoreLinkedBlobsForTableAsync(config, tbl, ct);
                    totalRestored += count;
                    results.Add(new { tableName = tbl, restoredCount = count, fileName = fi.Name });
                }
            }

            await WriteJsonAsync(ctx.Response, 200, new
            {
                policyName = policy.Name,
                totalRestored,
                restoreOrder,
                tables = results
            });
            return;
        }

        if (method == "GET" && path == "/api/purge/job")
        {
            PurgeJobStatus snapshot;
            lock (state.JobLock)
            {
                snapshot = state.ActiveJob ?? new PurgeJobStatus { Status = "IDLE" };
            }
            await WriteJsonAsync(ctx.Response, 200, snapshot);
            return;
        }

        if (method == "POST" && (path == "/api/purge/dry-run" || path == "/api/purge/live"))
        {
            bool isDryRun = path == "/api/purge/dry-run";
            if (!isDryRun)
            {
                var lic = DataLifecycleEngine.Core.Licensing.LicenseGuard.ValidateActiveLicense();
                var ent = DataLifecycleEngine.Core.Licensing.PlanEntitlements.FromValidation(lic);
                var violations = ent.ValidateConfiguration(config);
                if (violations.Count > 0)
                {
                    await WriteJsonAsync(ctx.Response, 403, new { error = string.Join(" ", violations) });
                    return;
                }
            }
            bool alreadyRunning = false;
            PurgeJobStatus job;
            lock (state.JobLock)
            {
                if (state.ActiveJob != null && state.ActiveJob.Status == "RUNNING")
                {
                    alreadyRunning = true;
                    job = state.ActiveJob;
                }
                else
                {
                    job = new PurgeJobStatus
                    {
                        JobId = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
                        PolicyName = policy.Name,
                        Status = "RUNNING",
                        IsDryRun = isDryRun,
                        PhaseLabel = isDryRun ? "Simulating dry-run..." : "Starting background purge..."
                    };
                    state.ActiveJob = job;
                }
            }

            if (alreadyRunning)
            {
                await WriteJsonAsync(ctx.Response, 409, new { error = "A purge job is already running in the background.", job });
                return;
            }

            // Capture snapshot of policy/config for background execution
            var jobConfig = config;
            var jobPolicy = policy;

            _ = Task.Run(async () =>
            {
                try
                {
                    var inspector = CreateInspector(jobConfig.TargetDatabase.Driver);
                    var vitalsMonitor = CreateVitalsMonitor(jobConfig.TargetDatabase.Driver);
                    var fks = await inspector.GetForeignKeysAsync(jobConfig.TargetDatabase.ConnectionString, ct);
                    var plan = TopologicalSorter.ComputeDeletionOrder(CollectInvolvedTables(jobPolicy), fks);

                    if (!isDryRun && !HasParquetArchives(jobConfig, jobPolicy))
                    {
                        lock (state.JobLock) { job.PhaseLabel = "Auto-archiving to Parquet before purge..."; }
                        var sink = StorageSinkFactory.CreateSink(jobConfig.StorageSink);
                        var archiver = new CascadeArchiver(new ParquetArchiver(sink));
                        await archiver.ArchivePolicyCascadeAsync(jobConfig.TargetDatabase.ConnectionString, jobPolicy, plan, ct);
                        if (jobPolicy.LinkedBlobColumns.Count > 0)
                        {
                            await DataLifecycleEngine.Cli.Helpers.LinkedBlobDbHelper.ArchiveLinkedBlobsForPolicyAsync(jobConfig, jobPolicy, ct);
                        }
                        lock (state.JobLock) { job.AutoArchived = true; }
                    }

                    var purger = new AdaptiveCascadePurger(vitalsMonitor, new SqliteCheckpointStore());
                    purger.OnBatchCompleted += (tbl, batchRows, vitals) =>
                    {
                        lock (state.JobLock)
                        {
                            job.CurrentTable = tbl;
                            job.TotalRowsPurged += batchRows;
                            job.LogSpacePercent = vitals.UsedLogSpacePercent;
                            job.PhaseLabel = $"Purging {tbl} ({job.TotalRowsPurged:N0} rows | Log: {vitals.UsedLogSpacePercent:F1}%)";
                        }
                    };
                    purger.OnThrottled += (tbl, vitals) =>
                    {
                        lock (state.JobLock)
                        {
                            job.LogSpacePercent = vitals.UsedLogSpacePercent;
                            job.PhaseLabel = $"Throttled on {tbl} (Log: {vitals.UsedLogSpacePercent:F1}% > {jobConfig.SafetyThresholds.MaxTransactionLogPercent:F0}%)";
                        }
                    };

                    var runResult = await purger.PurgeCascadeAsync(
                        jobConfig.TargetDatabase.ConnectionString,
                        jobPolicy,
                        plan,
                        new PurgeOptions
                        {
                            BatchSize = jobConfig.SafetyThresholds.MaxBatchSize,
                            ThrottlePauseMs = jobConfig.SafetyThresholds.ThrottlePauseMs,
                            MaxTransactionLogPercent = jobConfig.SafetyThresholds.MaxTransactionLogPercent,
                            DryRun = isDryRun
                        },
                        ct);

                    if (!isDryRun && runResult.CompletedSuccessfully && jobPolicy.LinkedBlobColumns.Count > 0)
                    {
                        await DataLifecycleEngine.Cli.Helpers.LinkedBlobDbHelper.DeleteLinkedBlobsForPolicyAsync(jobConfig, jobPolicy, ct);
                    }

                    lock (state.JobLock)
                    {
                        if (!isDryRun) state.LastPurgeResult = runResult;
                        job.CompletedSuccessfully = runResult.CompletedSuccessfully;
                        job.TotalRowsPurged = runResult.TotalRowsPurged;
                        job.TotalDurationSeconds = runResult.TotalDuration.TotalSeconds;
                        job.ErrorMessage = runResult.ErrorMessage;
                        job.Tables = runResult.TableResults.Select(t => (object)new
                        {
                            t.TableName,
                            t.Status,
                            t.RowsPurged,
                            durationSeconds = t.Duration.TotalSeconds
                        }).ToList();
                        job.Status = runResult.CompletedSuccessfully ? "COMPLETED" : "FAILED";
                        job.PhaseLabel = runResult.CompletedSuccessfully
                            ? (isDryRun ? "Dry-Run Complete" : "Live Purge Complete")
                            : $"Failed: {runResult.ErrorMessage}";
                    }
                }
                catch (Exception ex)
                {
                    lock (state.JobLock)
                    {
                        job.Status = "FAILED";
                        job.CompletedSuccessfully = false;
                        job.ErrorMessage = ex.Message;
                        job.PhaseLabel = $"Failed: {ex.Message}";
                    }
                }
            }, ct);

            await WriteJsonAsync(ctx.Response, 202, job);
            return;
        }

        if (method == "POST" && path == "/api/certify")
        {
            string policyArchiveDir = Path.Combine(config.StorageSink.LocalPath, policy.Name);
            var archives = new List<ArchiveMetadata>();

            if (Directory.Exists(policyArchiveDir))
            {
                var latestFiles = Directory.GetFiles(policyArchiveDir, "*.parquet")
                    .Select(f => new FileInfo(f))
                    .GroupBy(fi => Path.GetFileNameWithoutExtension(fi.Name).Split('_')[0], StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.OrderByDescending(fi => fi.LastWriteTimeUtc).First());

                foreach (var fi in latestFiles)
                {
                    string tableName = Path.GetFileNameWithoutExtension(fi.Name).Split('_')[0];
                    string checksum = await AuditCryptographer.ComputeFileSha256Async(fi.FullName, ct);
                    await using var fs = File.OpenRead(fi.FullName);
                    var data = await Parquet.Serialization.ParquetSerializer.DeserializeUntypedAsync(fs, cancellationToken: ct);

                    archives.Add(new ArchiveMetadata
                    {
                        TableName = tableName,
                        StorageLocation = fi.FullName,
                        Sha256Checksum = checksum,
                        CompressedSizeBytes = fi.Length,
                        OriginalSizeBytes = (long)(fi.Length * 2.5),
                        RowCount = data.Data.Count,
                        ArchivedAtUtc = fi.CreationTimeUtc
                    });
                }
            }

            var cert = await AuditCertificateService.CreateCertificateAsync(config, policy, archives, state.LastPurgeResult, null, ct);
            var (jsonPath, pdfPath) = await AuditCertificateService.ExportCertificateAsync(cert, "./audit-certificates", ct);

            await WriteJsonAsync(ctx.Response, 200, new
            {
                cert.CertificateId,
                issuedAtUtc = cert.IssuedAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
                cert.TotalRowsArchived,
                cert.TotalRowsPurged,
                cert.PayloadSha256Hash,
                cert.DigitalSignature,
                jsonPath = Path.GetFullPath(jsonPath),
                pdfPath = Path.GetFullPath(pdfPath),
                pdfFileName = Path.GetFileName(pdfPath)
            });
            return;
        }

        if (method == "GET" && path == "/api/blobs")
        {
            var firstBlob = config.BlobTargets.FirstOrDefault() ?? new BlobTargetConfig
            {
                Name = "media_and_traces",
                Provider = "local",
                SourceDirectory = "./blob-demo",
                Extensions = new List<string> { ".pdf", ".png", ".jpg", ".mp4", ".trace", ".log" },
                RetentionCutoff = "90d"
            };
            await WriteJsonAsync(ctx.Response, 200, new
            {
                name = firstBlob.Name,
                provider = firstBlob.Provider,
                sourceDirectory = firstBlob.SourceDirectory,
                container = firstBlob.Container ?? string.Empty,
                prefix = firstBlob.Prefix ?? string.Empty,
                extensions = string.Join(", ", firstBlob.Extensions),
                retentionCutoff = firstBlob.RetentionCutoff,
                archiveBeforePurge = firstBlob.ArchiveBeforePurge
            });
            return;
        }

        if (method == "POST" && path.StartsWith("/api/blobs/"))
        {
            using var doc = await ReadJsonBodyAsync(ctx.Request, ct);
            var r = doc.RootElement;
            var rule = new BlobTargetConfig
            {
                Name = r.TryGetProperty("name", out var n) && !string.IsNullOrWhiteSpace(n.GetString()) ? n.GetString()! : "media_and_traces",
                Provider = r.TryGetProperty("provider", out var pr) && !string.IsNullOrWhiteSpace(pr.GetString()) ? pr.GetString()! : "local",
                SourceDirectory = r.TryGetProperty("sourceDirectory", out var sd) ? (sd.GetString() ?? "./blob-demo") : "./blob-demo",
                Container = r.TryGetProperty("container", out var cn) && !string.IsNullOrWhiteSpace(cn.GetString()) ? cn.GetString() : null,
                Prefix = r.TryGetProperty("prefix", out var px) && !string.IsNullOrWhiteSpace(px.GetString()) ? px.GetString() : null,
                Extensions = (r.TryGetProperty("extensions", out var ex) ? (ex.GetString() ?? ".pdf,.png,.mp4,.trace") : ".pdf,.png,.mp4,.trace")
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                RetentionCutoff = r.TryGetProperty("retentionCutoff", out var rc) && !string.IsNullOrWhiteSpace(rc.GetString()) ? rc.GetString()! : "90d",
                ArchiveBeforePurge = true
            };

            if (path == "/api/blobs/save")
            {
                config.BlobTargets.Clear();
                config.BlobTargets.Add(rule);
                PolicyLoader.SaveToFile(configPath, config);
                await WriteJsonAsync(ctx.Response, 200, new { message = "Blob storage rule saved." });
                return;
            }

            if (rule.Provider.Equals("azure", StringComparison.OrdinalIgnoreCase))
            {
                var lic = DataLifecycleEngine.Core.Licensing.LicenseGuard.ValidateActiveLicense();
                var ent = DataLifecycleEngine.Core.Licensing.PlanEntitlements.FromValidation(lic);
                if (!ent.AllowAzureBlobStorage)
                {
                    await WriteJsonAsync(ctx.Response, 403, new
                    {
                        error = $"Plan '{ent.DisplayName}' does not include Azure Blob Storage. Upgrade to Pro or Enterprise."
                    });
                    return;
                }
            }

            var sourceProvider = BlobLifecycleEngine.CreateSourceProvider(rule, config.StorageSink);
            var archiveProvider = DataLifecycleEngine.Cli.Helpers.LinkedBlobDbHelper.CreateArchiveProvider(config.StorageSink);
            var blobEngine = new BlobLifecycleEngine(sourceProvider, archiveProvider, config.StorageSink.LocalPath);
            if (path == "/api/blobs/scan")
            {
                var scan = await blobEngine.ScanAsync(rule, ct);
                await WriteJsonAsync(ctx.Response, 200, scan);
                return;
            }
            if (path == "/api/blobs/archive")
            {
                var arch = await blobEngine.ArchiveAsync(rule, ct);
                await WriteJsonAsync(ctx.Response, 200, arch);
                return;
            }
            if (path == "/api/blobs/dry-run" || path == "/api/blobs/purge")
            {
                var purge = await blobEngine.PurgeAsync(rule, dryRun: path == "/api/blobs/dry-run", ct);
                await WriteJsonAsync(ctx.Response, 200, purge);
                return;
            }
            if (path == "/api/blobs/restore")
            {
                var restore = await blobEngine.RestoreAsync(rule, null, ct);
                await WriteJsonAsync(ctx.Response, 200, restore);
                return;
            }
        }

        if (method == "GET" && path == "/api/certificates/download")
        {
            string? fileName = ctx.Request.QueryString["file"];
            if (string.IsNullOrWhiteSpace(fileName))
            {
                await WriteJsonAsync(ctx.Response, 400, new { error = "Missing file parameter" });
                return;
            }

            string safeFile = Path.Combine(Path.GetFullPath("./audit-certificates"), Path.GetFileName(fileName));
            if (!File.Exists(safeFile))
            {
                await WriteJsonAsync(ctx.Response, 404, new { error = "Certificate file not found" });
                return;
            }

            byte[] fileBytes = await File.ReadAllBytesAsync(safeFile, ct);
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = safeFile.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                ? "application/pdf"
                : "application/json";
            ctx.Response.AddHeader("Content-Disposition", $"inline; filename=\"{Path.GetFileName(safeFile)}\"");
            await ctx.Response.OutputStream.WriteAsync(fileBytes, ct);
            ctx.Response.Close();
            return;
        }

        if (method == "POST" && path == "/api/verify")
        {
            using var doc = await ReadJsonBodyAsync(ctx.Request, ct);
            string jsonPath = doc.RootElement.GetProperty("jsonPath").GetString() ?? string.Empty;

            var cert = await JsonCertificateGenerator.LoadFromFileAsync(jsonPath, ct);
            var res = await AuditCryptographer.VerifyCertificateAsync(cert, null, true, ct);

            await WriteJsonAsync(ctx.Response, 200, new
            {
                cert.CertificateId,
                res.IsValid,
                res.SignatureValid,
                res.ArchiveFilesIntact,
                res.VerifiedFileCount,
                totalFiles = cert.TableRecords.Count,
                res.Message,
                res.Violations
            });
            return;
        }

        await WriteJsonAsync(ctx.Response, 404, new { error = "Not found" });
    }

    private static void TryOpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch
        {
            // Ignore if running in headless environment
        }
    }

    private static async Task<JsonDocument> ReadJsonBodyAsync(HttpListenerRequest request, CancellationToken ct)
    {
        using var reader = new StreamReader(request.InputStream, request.ContentEncoding);
        string body = await reader.ReadToEndAsync(ct);
        return JsonDocument.Parse(body);
    }

    private static ICatalogInspector CreateInspector(string driver) =>
        driver.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" or "npgsql" => new PostgresCatalogInspector(),
            _ => new SqlServerCatalogInspector()
        };

    private static IDatabaseVitalsMonitor CreateVitalsMonitor(string driver) =>
        driver.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" or "npgsql" => new PostgresVitalsMonitor(),
            _ => new SqlServerVitalsMonitor()
        };

    private static bool HasParquetArchives(RetentionConfiguration config, RetentionPolicy policy)
    {
        string policyArchiveDir = Path.Combine(config.StorageSink.LocalPath, policy.Name);
        if (!Directory.Exists(policyArchiveDir)) return false;
        return Directory.GetFiles(policyArchiveDir, "*.parquet").Length > 0;
    }

    private static List<CascadeChild> BuildCascadeChildren(
        string parentTable,
        List<ForeignKeyInfo> allFks,
        HashSet<string> visited)
    {
        var children = allFks
            .Where(fk => string.Equals(fk.ParentTable, parentTable, StringComparison.OrdinalIgnoreCase)
                      && !visited.Contains(fk.ChildTable))
            .GroupBy(fk => fk.ChildTable, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        var result = new List<CascadeChild>();
        foreach (var fk in children)
        {
            visited.Add(fk.ChildTable);
            result.Add(new CascadeChild
            {
                Table = fk.ChildTable,
                ForeignKey = fk.ChildColumn,
                Children = BuildCascadeChildren(fk.ChildTable, allFks, visited)
            });
        }
        return result;
    }

    private static HashSet<string> CollectInvolvedTables(RetentionPolicy policy)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { policy.RootTable };
        void Traverse(IEnumerable<CascadeChild> children)
        {
            foreach (var child in children)
            {
                set.Add(child.Table);
                if (child.Children.Count > 0) Traverse(child.Children);
            }
        }
        Traverse(policy.CascadeChildren);
        return set;
    }

    private static async Task WriteJsonAsync(HttpListenerResponse response, int statusCode, object payload)
    {
        string json = JsonSerializer.Serialize(payload, JsonOptions);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        await response.OutputStream.WriteAsync(bytes);
        response.Close();
    }
}
