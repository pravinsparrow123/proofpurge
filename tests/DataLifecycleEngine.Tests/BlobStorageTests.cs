using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using DataLifecycleEngine.BlobStorage;
using DataLifecycleEngine.Core.Config;
using Xunit;

namespace DataLifecycleEngine.Tests;

public class BlobStorageTests
{
    private static string CreateTempWorkspace()
    {
        string root = Path.Combine(Path.GetTempPath(), $"pp_blob_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return root;
    }

    [Fact]
    public void Scan_MatchesOldFilesByExtensionAndCutoff_IgnoresRecentAndExcluded()
    {
        string root = CreateTempWorkspace();
        try
        {
            string sourceDir = Path.Combine(root, "uploads");
            Directory.CreateDirectory(Path.Combine(sourceDir, "2024"));

            string oldPdf = Path.Combine(sourceDir, "2024", "invoice.pdf");
            string oldVideo = Path.Combine(sourceDir, "clip.mp4");
            string oldTrace = Path.Combine(sourceDir, "app.trace");
            string recentPng = Path.Combine(sourceDir, "recent.png");
            string excludedTxt = Path.Combine(sourceDir, "notes.txt");

            File.WriteAllText(oldPdf, "pdf-content");
            File.WriteAllText(oldVideo, "video-content");
            File.WriteAllText(oldTrace, "trace-content");
            File.WriteAllText(recentPng, "png-content");
            File.WriteAllText(excludedTxt, "txt-content");

            DateTime oldTime = DateTime.UtcNow.AddDays(-120);
            File.SetLastWriteTimeUtc(oldPdf, oldTime);
            File.SetLastWriteTimeUtc(oldVideo, oldTime);
            File.SetLastWriteTimeUtc(oldTrace, oldTime);
            File.SetLastWriteTimeUtc(excludedTxt, oldTime);
            File.SetLastWriteTimeUtc(recentPng, DateTime.UtcNow.AddDays(-5));

            var engine = new BlobLifecycleEngine(Path.Combine(root, "archives"));
            var rule = new BlobTargetConfig
            {
                Name = "media_and_traces",
                SourceDirectory = sourceDir,
                Extensions = new List<string> { ".pdf", ".png", ".mp4", ".trace" },
                RetentionCutoff = "90d"
            };

            var scan = engine.Scan(rule);

            Assert.Equal(3, scan.FileCount);
            Assert.Equal(1, scan.CountByExtension[".pdf"]);
            Assert.Equal(1, scan.CountByExtension[".mp4"]);
            Assert.Equal(1, scan.CountByExtension[".trace"]);
            Assert.DoesNotContain(scan.Candidates, c => c.FullPath == recentPng);
            Assert.DoesNotContain(scan.Candidates, c => c.FullPath == excludedTxt);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task PurgeAsync_DryRun_DoesNotDeleteFiles()
    {
        string root = CreateTempWorkspace();
        try
        {
            string sourceDir = Path.Combine(root, "traces");
            Directory.CreateDirectory(sourceDir);
            string oldLog = Path.Combine(sourceDir, "server.log");
            File.WriteAllText(oldLog, "old trace log");
            File.SetLastWriteTimeUtc(oldLog, DateTime.UtcNow.AddDays(-200));

            var engine = new BlobLifecycleEngine(Path.Combine(root, "archives"));
            var rule = new BlobTargetConfig
            {
                Name = "trace_logs",
                SourceDirectory = sourceDir,
                Extensions = new List<string> { ".log" },
                RetentionCutoff = "30d"
            };

            var res = await engine.PurgeAsync(rule, dryRun: true);

            Assert.True(res.IsDryRun);
            Assert.Equal(1, res.FilesDeleted);
            Assert.True(File.Exists(oldLog));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task PurgeAndRestore_AutoArchivesAndRestoresIdempotently()
    {
        string root = CreateTempWorkspace();
        try
        {
            string sourceDir = Path.Combine(root, "media");
            Directory.CreateDirectory(Path.Combine(sourceDir, "pdfs"));
            string oldPdf = Path.Combine(sourceDir, "pdfs", "report.pdf");
            string recentImg = Path.Combine(sourceDir, "avatar.png");

            File.WriteAllText(oldPdf, "confidential-pdf-bytes");
            File.WriteAllText(recentImg, "active-png-bytes");

            File.SetLastWriteTimeUtc(oldPdf, DateTime.UtcNow.AddDays(-180));
            File.SetLastWriteTimeUtc(recentImg, DateTime.UtcNow.AddDays(-1));

            var engine = new BlobLifecycleEngine(Path.Combine(root, "archives"));
            var rule = new BlobTargetConfig
            {
                Name = "pdf_cleanup",
                SourceDirectory = sourceDir,
                Extensions = new List<string> { ".pdf", ".png" },
                RetentionCutoff = "90d",
                ArchiveBeforePurge = true
            };

            // Live purge without manual archive first -> Pre-Purge Safety Guard auto-archives to ZIP
            var purgeRes = await engine.PurgeAsync(rule, dryRun: false);

            Assert.False(purgeRes.IsDryRun);
            Assert.True(purgeRes.AutoArchived);
            Assert.Equal(1, purgeRes.FilesDeleted);
            Assert.False(File.Exists(oldPdf));
            Assert.True(File.Exists(recentImg));
            Assert.True(File.Exists(purgeRes.ArchiveZipPath));

            // Restore deleted files back
            var restoreRes1 = engine.Restore(rule);
            Assert.Equal(1, restoreRes1.FilesRestored);
            Assert.Equal(0, restoreRes1.FilesSkippedExisting);
            Assert.True(File.Exists(oldPdf));
            Assert.Equal("confidential-pdf-bytes", File.ReadAllText(oldPdf));

            // Idempotent second restore skips existing files cleanly
            var restoreRes2 = engine.Restore(rule);
            Assert.Equal(0, restoreRes2.FilesRestored);
            Assert.Equal(1, restoreRes2.FilesSkippedExisting);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
