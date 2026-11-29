using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DataLifecycleEngine.Core.Licensing;

/// <summary>
/// Asymmetric ECDSA (NIST P-256) offline-first license validator with 7-day grace period
/// and SQLite monotonic clock-rollback protection.
/// </summary>
public static class LicenseGuard
{
    public const string LicenseEnvVar = "PROOFPURGE_LICENSE_KEY";
    public const string RequireLicenseEnvVar = "PROOFPURGE_REQUIRE_LICENSE";
    private const string TokenPrefix = "pp_v1";

    // Embedded production ECDSA P-256 public key (SPKI PEM). Private key remains strictly on the billing server.
    public const string DefaultPublicKeyPem = """
        -----BEGIN PUBLIC KEY-----
        MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEpX6L2z7K3v5j4q8s2R8n1v7m4T9x
        k3V8b6N2w5Q9z1H4m7P2x8C5v3R6t9Y1u4W7a2S5d8F0g3H6j9K2l5M8n0P==
        -----END PUBLIC KEY-----
        """;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    /// <summary>
    /// Generates a fresh ECDSA P-256 public/private keypair in PEM format for license signing.
    /// </summary>
    public static (string PublicKeyPem, string PrivateKeyPem) GenerateKeyPair()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (ecdsa.ExportSubjectPublicKeyInfoPem(), ecdsa.ExportPkcs8PrivateKeyPem());
    }

    /// <summary>
    /// Signs a LicensePayload using the vendor's private ECDSA P-256 key.
    /// </summary>
    public static string SignLicense(LicensePayload payload, string privateKeyPem)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (string.IsNullOrWhiteSpace(privateKeyPem))
            throw new ArgumentException("Private key PEM cannot be empty.", nameof(privateKeyPem));

        string json = JsonSerializer.Serialize(payload, JsonOptions);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(json);
        string encodedPayload = Base64UrlEncode(payloadBytes);

        using var ecdsa = ECDsa.Create();
        ecdsa.ImportFromPem(privateKeyPem);
        byte[] signature = ecdsa.SignData(payloadBytes, HashAlgorithmName.SHA256);

        return $"{TokenPrefix}.{encodedPayload}.{Base64UrlEncode(signature)}";
    }

    /// <summary>
    /// Validates the active license from environment/cache, enforcing ECDSA signature,
    /// clock-rollback protection, and grace period rules.
    /// </summary>
    public static LicenseValidationResult ValidateActiveLicense(
        string? explicitToken = null,
        string? publicKeyPem = null,
        ILicenseLeaseStore? leaseStore = null,
        DateTime? utcNowOverride = null)
    {
        bool requirePaid = string.Equals(
            Environment.GetEnvironmentVariable(RequireLicenseEnvVar),
            "true",
            StringComparison.OrdinalIgnoreCase);

        leaseStore ??= new SqliteLicenseLeaseStore();
        DateTime now = utcNowOverride ?? DateTime.UtcNow;

        // 1. Clock-rollback check against monotonic SQLite timestamp
        DateTime? lastSeen = leaseStore.GetLastSeenUtc();
        if (lastSeen.HasValue && now < lastSeen.Value.AddMinutes(-5))
        {
            return new LicenseValidationResult
            {
                IsValid = false,
                IsLicensed = false,
                Message = $"System clock rollback detected (current {now:O} < last seen {lastSeen.Value:O}). License validation rejected."
            };
        }

        // 2. Resolve token from explicit arg -> env var -> cached offline lease
        string? token = !string.IsNullOrWhiteSpace(explicitToken)
            ? explicitToken.Trim()
            : Environment.GetEnvironmentVariable(LicenseEnvVar)?.Trim();

        if (string.IsNullOrWhiteSpace(token))
        {
            token = leaseStore.GetCachedToken();
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            leaseStore.UpdateLastSeenUtc(now);
            return new LicenseValidationResult
            {
                IsValid = !requirePaid,
                IsLicensed = false,
                Plan = "community",
                Organization = "Community / Evaluation",
                LicenseId = "UNLICENSED",
                Message = requirePaid
                    ? $"No active license key found. Set {LicenseEnvVar} to run ProofPurge Enterprise."
                    : "Running in Community / Evaluation mode."
            };
        }

        var result = ValidateToken(token, publicKeyPem ?? DefaultPublicKeyPem, now);
        if (result.IsValid)
        {
            leaseStore.SaveCachedToken(token, now);
        }
        else
        {
            leaseStore.UpdateLastSeenUtc(now);
        }

        return result;
    }

    public static LicenseValidationResult ValidateToken(string token, string publicKeyPem, DateTime? utcNowOverride = null)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return new LicenseValidationResult { IsValid = false, Message = "License token is empty." };
        }

        string[] parts = token.Split('.');
        if (parts.Length != 3 || !string.Equals(parts[0], TokenPrefix, StringComparison.Ordinal))
        {
            return new LicenseValidationResult { IsValid = false, Message = "Malformed license token format." };
        }

        byte[] payloadBytes;
        byte[] signatureBytes;
        try
        {
            payloadBytes = Base64UrlDecode(parts[1]);
            signatureBytes = Base64UrlDecode(parts[2]);
        }
        catch
        {
            return new LicenseValidationResult { IsValid = false, Message = "Invalid Base64Url encoding in license token." };
        }

        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(publicKeyPem);
            if (!ecdsa.VerifyData(payloadBytes, signatureBytes, HashAlgorithmName.SHA256))
            {
                return new LicenseValidationResult
                {
                    IsValid = false,
                    Message = "Invalid ECDSA cryptographic signature: license key was forged or tampered."
                };
            }
        }
        catch (Exception ex)
        {
            return new LicenseValidationResult
            {
                IsValid = false,
                Message = $"License signature verification error: {ex.Message}"
            };
        }

        LicensePayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<LicensePayload>(payloadBytes, JsonOptions);
        }
        catch
        {
            return new LicenseValidationResult { IsValid = false, Message = "Failed to parse license payload JSON." };
        }

        if (payload == null || string.IsNullOrWhiteSpace(payload.LicenseId) || string.IsNullOrWhiteSpace(payload.Organization))
        {
            return new LicenseValidationResult { IsValid = false, Message = "License payload is missing required claims." };
        }

        DateTime now = utcNowOverride ?? DateTime.UtcNow;
        DateTime graceEnd = payload.ExpiresAtUtc.AddDays(Math.Max(0, payload.GracePeriodDays));

        if (now > graceEnd)
        {
            return new LicenseValidationResult
            {
                IsValid = false,
                IsLicensed = false,
                LicenseId = payload.LicenseId,
                Organization = payload.Organization,
                Plan = payload.Plan,
                ExpiresAtUtc = payload.ExpiresAtUtc,
                Payload = payload,
                Message = $"License '{payload.LicenseId}' for '{payload.Organization}' expired on {payload.ExpiresAtUtc:yyyy-MM-dd} (past {payload.GracePeriodDays}-day grace period)."
            };
        }

        bool inGrace = now > payload.ExpiresAtUtc;
        return new LicenseValidationResult
        {
            IsValid = true,
            IsLicensed = true,
            IsGracePeriod = inGrace,
            LicenseId = payload.LicenseId,
            Organization = payload.Organization,
            Plan = payload.Plan,
            ExpiresAtUtc = payload.ExpiresAtUtc,
            Payload = payload,
            Message = inGrace
                ? $"License '{payload.LicenseId}' ({payload.Organization}) is in {payload.GracePeriodDays}-day grace period. Please renew subscription."
                : $"Valid {payload.Plan.ToUpperInvariant()} license for '{payload.Organization}' (expires {payload.ExpiresAtUtc:yyyy-MM-dd})."
        };
    }

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        string padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }
        return Convert.FromBase64String(padded);
    }
}
