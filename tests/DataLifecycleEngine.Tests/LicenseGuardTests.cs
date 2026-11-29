using System;
using System.IO;
using DataLifecycleEngine.Core.Licensing;
using Xunit;

namespace DataLifecycleEngine.Tests;

public class LicenseGuardTests
{
    private sealed class InMemoryLeaseStore : ILicenseLeaseStore
    {
        public DateTime? LastSeen { get; set; }
        public string? CachedToken { get; set; }

        public DateTime? GetLastSeenUtc() => LastSeen;
        public void UpdateLastSeenUtc(DateTime utcNow) => LastSeen = utcNow;
        public string? GetCachedToken() => CachedToken;
        public void SaveCachedToken(string token, DateTime? utcNow = null)
        {
            CachedToken = token;
            LastSeen = utcNow ?? DateTime.UtcNow;
        }
    }

    [Fact]
    public void SignAndValidateToken_ValidEcdsaLicense_Succeeds()
    {
        var (pubPem, privPem) = LicenseGuard.GenerateKeyPair();
        var payload = new LicensePayload
        {
            LicenseId = "LIC-2026-PRO-001",
            Organization = "Acme FinTech Ltd",
            Plan = "pro",
            MaxDatabases = 3,
            IssuedAtUtc = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            ExpiresAtUtc = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            GracePeriodDays = 7
        };

        string token = LicenseGuard.SignLicense(payload, privPem);
        var result = LicenseGuard.ValidateToken(token, pubPem, new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc));

        Assert.True(result.IsValid);
        Assert.True(result.IsLicensed);
        Assert.False(result.IsGracePeriod);
        Assert.Equal("LIC-2026-PRO-001", result.LicenseId);
        Assert.Equal("Acme FinTech Ltd", result.Organization);
        Assert.Equal("pro", result.Plan);
    }

    [Fact]
    public void ValidateToken_TamperedPayload_FailsSignatureVerification()
    {
        var (pubPem, privPem) = LicenseGuard.GenerateKeyPair();
        var payload = new LicensePayload
        {
            LicenseId = "LIC-001",
            Organization = "Acme",
            Plan = "pro",
            ExpiresAtUtc = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        string token = LicenseGuard.SignLicense(payload, privPem);
        string[] parts = token.Split('.');

        // Tamper with payload bytes (replace with a different Base64Url payload)
        string forgedPayloadJson = "{\"licenseId\":\"LIC-001\",\"organization\":\"Evil\",\"plan\":\"enterprise\",\"expiresAtUtc\":\"2099-01-01T00:00:00Z\"}";
        string forgedB64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(forgedPayloadJson))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        string forgedToken = $"{parts[0]}.{forgedB64}.{parts[2]}";
        var result = LicenseGuard.ValidateToken(forgedToken, pubPem, new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc));

        Assert.False(result.IsValid);
        Assert.Contains("Invalid ECDSA cryptographic signature", result.Message);
    }

    [Fact]
    public void ValidateToken_WrongPublicKey_Fails()
    {
        var (_, privPem1) = LicenseGuard.GenerateKeyPair();
        var (pubPem2, _) = LicenseGuard.GenerateKeyPair();

        string token = LicenseGuard.SignLicense(new LicensePayload
        {
            LicenseId = "LIC-002",
            Organization = "Acme",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        }, privPem1);

        var result = LicenseGuard.ValidateToken(token, pubPem2);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void ValidateToken_WithinGracePeriod_SucceedsWithGraceFlag()
    {
        var (pubPem, privPem) = LicenseGuard.GenerateKeyPair();
        var expires = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        string token = LicenseGuard.SignLicense(new LicensePayload
        {
            LicenseId = "LIC-GRACE",
            Organization = "Acme",
            ExpiresAtUtc = expires,
            GracePeriodDays = 7
        }, privPem);

        // 3 days after expiry (still inside 7-day grace window)
        var result = LicenseGuard.ValidateToken(token, pubPem, expires.AddDays(3));

        Assert.True(result.IsValid);
        Assert.True(result.IsGracePeriod);
    }

    [Fact]
    public void ValidateToken_PastGracePeriod_Fails()
    {
        var (pubPem, privPem) = LicenseGuard.GenerateKeyPair();
        var expires = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        string token = LicenseGuard.SignLicense(new LicensePayload
        {
            LicenseId = "LIC-EXPIRED",
            Organization = "Acme",
            ExpiresAtUtc = expires,
            GracePeriodDays = 7
        }, privPem);

        // 8 days after expiry (past 7-day grace window)
        var result = LicenseGuard.ValidateToken(token, pubPem, expires.AddDays(8));

        Assert.False(result.IsValid);
        Assert.Contains("expired", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateActiveLicense_ClockRollbackDetected_RejectsLicense()
    {
        var (pubPem, privPem) = LicenseGuard.GenerateKeyPair();
        var store = new InMemoryLeaseStore
        {
            LastSeen = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc)
        };

        string token = LicenseGuard.SignLicense(new LicensePayload
        {
            LicenseId = "LIC-003",
            Organization = "Acme",
            ExpiresAtUtc = new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc)
        }, privPem);

        // Simulate system clock rolled back by 2 days
        var result = LicenseGuard.ValidateActiveLicense(
            token,
            pubPem,
            store,
            utcNowOverride: new DateTime(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc));

        Assert.False(result.IsValid);
        Assert.Contains("clock rollback", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SqliteLicenseLeaseStore_CachesTokenAndTracksMonotonicClock()
    {
        string tempDb = Path.Combine(Path.GetTempPath(), $"lic_test_{Guid.NewGuid():N}.db");
        try
        {
            var store = new SqliteLicenseLeaseStore(tempDb);
            var (pubPem, privPem) = LicenseGuard.GenerateKeyPair();
            var now = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

            string token = LicenseGuard.SignLicense(new LicensePayload
            {
                LicenseId = "LIC-SQLITE",
                Organization = "SqliteCorp",
                ExpiresAtUtc = now.AddDays(30)
            }, privPem);

            var res1 = LicenseGuard.ValidateActiveLicense(token, pubPem, store, now);
            Assert.True(res1.IsValid);

            // Subsequent run without explicit token reads cached offline lease from SQLite
            var res2 = LicenseGuard.ValidateActiveLicense(null, pubPem, store, now.AddHours(1));
            Assert.True(res2.IsValid);
            Assert.Equal("LIC-SQLITE", res2.LicenseId);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }
}
