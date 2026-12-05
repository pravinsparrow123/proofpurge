using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DataLifecycleEngine.BlobStorage;
using DataLifecycleEngine.Core.Config;
using DataLifecycleEngine.Core.Licensing;
using Spectre.Console;
using Spectre.Console.Cli;

namespace DataLifecycleEngine.Cli.Commands;

public class BlobsCommandSettings : CommandSettings
{
    [CommandOption("-c|--config <PATH>")]
    [Description("Path to retention-policy YAML configuration file.")]
    public string ConfigPath { get; set; } = "configs/retention-policy.example.yaml";

    [CommandOption("-a|--action <ACTION>")]
    [Description("Action to run: scan | archive | dry-run | purge | restore.")]
    public string Action { get; set; } = "scan";

    [CommandOption("--dir <PATH>")]
    [Description("Optional ad-hoc source directory (overrides YAML blob_targets).")]
    public string? DirectoryPath { get; set; }

    [CommandOption("--ext <EXTENSIONS>")]
    [Description("Comma-separated extensions (e.g. .pdf,.png,.mp4,.trace).")]
    public string? Extensions { get; set; }

    [CommandOption("--cutoff <INTERVAL>")]
    [Description("Retention age cutoff (e.g. 90d, 12m, 3y).")]
    public string Cutoff { get; set; } = "90d";

    [CommandOption("--force")]
    [Description("Bypass confirmation prompt on live blob purge.")]
    public bool Force { get; set; }
}

public class BlobsCommand : AsyncCommand<BlobsCommandSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, BlobsCommandSettings settings, CancellationToken cancellationToken)
    {
        AnsiConsole.Write(new FigletText("Blob Purger").Color(Color.Teal));
        AnsiConsole.MarkupLine("[bold teal]Unstructured File & Blob Lifecycle Engine (PDF, Images, Videos, Traces)[/]\n");

        var license = LicenseGuard.ValidateActiveLicense();
        if (!license.IsValid)
        {
            AnsiConsole.MarkupLine($"[red]License Error:[/] {Markup.Escape(license.Message)}");
            return 1;
        }

        string archiveBase = "./archives";
        var rules = new List<BlobTargetConfig>();

        if (!string.IsNullOrWhiteSpace(settings.DirectoryPath))
        {
            rules.Add(new BlobTargetConfig
            {
                Name = "adhoc_blob_rule",
                SourceDirectory = settings.DirectoryPath,
                Extensions = string.IsNullOrWhiteSpace(settings.Extensions)
                    ? new List<string> { ".pdf", ".png", ".jpg", ".jpeg", ".mp4", ".trace", ".log" }
                    : settings.Extensions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                RetentionCutoff = settings.Cutoff,
                ArchiveBeforePurge = true
            });
        }
        else if (File.Exists(settings.ConfigPath))
        {
            var cfg = PolicyLoader.LoadFromFile(settings.ConfigPath);
            archiveBase = cfg.StorageSink.LocalPath;
            rules.AddRange(cfg.BlobTargets);
        }

        if (rules.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No blob_targets configured. Pass --dir <FOLDER> or add blob_targets in your YAML config.[/]");
            return 0;
        }

        var engine = new BlobLifecycleEngine(archiveBase);
        string action = settings.Action.Trim().ToLowerInvariant();

        foreach (var rule in rules)
        {
            AnsiConsole.Write(new Rule($"[yellow]Blob Rule: {Markup.Escape(rule.Name)} ({Markup.Escape(rule.SourceDirectory)})[/]").LeftJustified());

            switch (action)
            {
                case "scan":
                {
                    var scan = engine.Scan(rule);
                    var table = new Table().Border(TableBorder.Rounded);
                    table.AddColumn("Extension");
                    table.AddColumn("Matching Files");
                    foreach (var kv in scan.CountByExtension.OrderByDescending(k => k.Value))
                    {
                        table.AddRow(kv.Key, kv.Value.ToString("N0"));
                    }
                    AnsiConsole.Write(table);
                    AnsiConsole.MarkupLine($"[green]✓ Found {scan.FileCount:N0} files ({scan.TotalSizeBytes / (1024.0 * 1024.0):F2} MB) older than {rule.RetentionCutoff}.[/]\n");
                    break;
                }
                case "archive":
                {
                    var arch = await engine.ArchiveAsync(rule, cancellationToken);
                    AnsiConsole.MarkupLine($"[green]✓ Archived {arch.FileCount:N0} files to[/] [cyan]{Markup.Escape(arch.ArchiveZipPath)}[/]");
                    if (!string.IsNullOrEmpty(arch.Sha256Checksum))
                        AnsiConsole.MarkupLine($"[dim]SHA-256: {arch.Sha256Checksum}[/]\n");
                    break;
                }
                case "dry-run":
                case "purge":
                {
                    bool dryRun = action == "dry-run";
                    if (!dryRun && !settings.Force && !AnsiConsole.Confirm($"[red]Delete matching files in '{Markup.Escape(rule.SourceDirectory)}'?[/]", false))
                    {
                        AnsiConsole.MarkupLine("[grey]Skipped.[/]");
                        continue;
                    }
                    var res = await engine.PurgeAsync(rule, dryRun, cancellationToken);
                    string tag = dryRun ? "DRY-RUN" : "LIVE PURGE";
                    AnsiConsole.MarkupLine($"[green]✓ {tag}:[/] {res.FilesDeleted:N0} files ({res.BytesFreed / (1024.0 * 1024.0):F2} MB) in {res.Duration.TotalSeconds:F2}s.\n");
                    break;
                }
                case "restore":
                {
                    var res = engine.Restore(rule);
                    AnsiConsole.MarkupLine($"[green]✓ Restored {res.FilesRestored:N0} files[/] (skipped {res.FilesSkippedExisting:N0} already present) from [cyan]{Markup.Escape(res.ArchiveZipPath)}[/].\n");
                    break;
                }
                default:
                    AnsiConsole.MarkupLine($"[red]Unknown action '{Markup.Escape(action)}'. Use scan | archive | dry-run | purge | restore.[/]");
                    return 1;
            }
        }

        return 0;
    }
}
