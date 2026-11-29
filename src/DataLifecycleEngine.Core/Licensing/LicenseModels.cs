using System;

namespace DataLifecycleEngine.Core.Licensing;

public sealed class LicensePayload
{
    public string LicenseId { get; set; } = string.Empty;
    public string Organization { get; set; } = string.Empty;
    public string Plan { get; set; } = "community"; // community | pro | enterprise
    public int MaxDatabases { get; set; } = 1;
    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; } = DateTime.UtcNow.AddDays(30);
    public int GracePeriodDays { get; set; } = 7;
}

public sealed class LicenseValidationResult
{
    public bool IsValid { get; set; }
    public bool IsLicensed { get; set; }
    public bool IsGracePeriod { get; set; }
    public string LicenseId { get; set; } = "UNLICENSED";
    public string Organization { get; set; } = "Community / Evaluation";
    public string Plan { get; set; } = "community";
    public DateTime? ExpiresAtUtc { get; set; }
    public string Message { get; set; } = string.Empty;
    public LicensePayload? Payload { get; set; }
}

public interface ILicenseLeaseStore
{
    DateTime? GetLastSeenUtc();
    void UpdateLastSeenUtc(DateTime utcNow);
    string? GetCachedToken();
    void SaveCachedToken(string token, DateTime? utcNow = null);
}
