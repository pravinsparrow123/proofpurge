using System;
using System.Collections.Generic;
using DataLifecycleEngine.Core.Config;

namespace DataLifecycleEngine.Core.Licensing;

/// <summary>
/// Defines feature and capacity restrictions enforced for each ProofPurge pricing tier
/// (community | pro | enterprise).
/// </summary>
public sealed record PlanEntitlements(
    string Plan,
    string DisplayName,
    int MonthlyPriceUsd,
    int MaxPolicies,
    long MaxRowsPerLivePurge,
    bool AllowAzureBlobStorage,
    bool AllowLinkedBlobColumns,
    bool AllowRemoteUiHost,
    bool UnwatermarkedPdfCertificate)
{
    public static PlanEntitlements Community { get; } = new(
        Plan: "community",
        DisplayName: "Community",
        MonthlyPriceUsd: 0,
        MaxPolicies: 1,
        MaxRowsPerLivePurge: 50_000,
        AllowAzureBlobStorage: false,
        AllowLinkedBlobColumns: false,
        AllowRemoteUiHost: false,
        UnwatermarkedPdfCertificate: false);

    public static PlanEntitlements Pro { get; } = new(
        Plan: "pro",
        DisplayName: "Pro",
        MonthlyPriceUsd: 299,
        MaxPolicies: 10,
        MaxRowsPerLivePurge: long.MaxValue,
        AllowAzureBlobStorage: true,
        AllowLinkedBlobColumns: true,
        AllowRemoteUiHost: false,
        UnwatermarkedPdfCertificate: true);

    public static PlanEntitlements Enterprise { get; } = new(
        Plan: "enterprise",
        DisplayName: "Enterprise",
        MonthlyPriceUsd: 999,
        MaxPolicies: int.MaxValue,
        MaxRowsPerLivePurge: long.MaxValue,
        AllowAzureBlobStorage: true,
        AllowLinkedBlobColumns: true,
        AllowRemoteUiHost: true,
        UnwatermarkedPdfCertificate: true);

    public static PlanEntitlements ForPlan(string? plan) =>
        (plan ?? "community").Trim().ToLowerInvariant() switch
        {
            "pro" or "professional" => Pro,
            "enterprise" or "ent" => Enterprise,
            _ => Community
        };

    public static PlanEntitlements FromValidation(LicenseValidationResult validation) =>
        validation.IsValid && validation.IsLicensed
            ? ForPlan(validation.Plan)
            : Community;

    /// <summary>
    /// Validates a RetentionConfiguration against the active plan's feature and policy-count limits.
    /// </summary>
    public List<string> ValidateConfiguration(RetentionConfiguration config)
    {
        var violations = new List<string>();

        if (config.Policies.Count > MaxPolicies)
        {
            violations.Add(
                $"Plan '{DisplayName}' allows at most {MaxPolicies} retention policy/policies (found {config.Policies.Count}). Upgrade to Pro or Enterprise.");
        }

        if (!AllowAzureBlobStorage &&
            string.Equals(config.StorageSink.Type, "azure", StringComparison.OrdinalIgnoreCase))
        {
            violations.Add(
                $"Azure Blob Storage sink requires a Pro or Enterprise license (current plan: '{DisplayName}').");
        }

        if (!AllowAzureBlobStorage &&
            config.BlobTargets.Exists(b => string.Equals(b.Provider, "azure", StringComparison.OrdinalIgnoreCase)))
        {
            violations.Add(
                $"Azure Blob Storage targets require a Pro or Enterprise license (current plan: '{DisplayName}').");
        }

        if (!AllowLinkedBlobColumns &&
            config.Policies.Exists(p => p.LinkedBlobColumns.Count > 0))
        {
            violations.Add(
                $"Database-to-blob linking (linked_blob_columns) requires a Pro or Enterprise license (current plan: '{DisplayName}').");
        }

        return violations;
    }

    public (bool Allowed, string? Reason) CanPurgeRowCount(long candidateRows, bool isDryRun)
    {
        if (isDryRun || candidateRows <= MaxRowsPerLivePurge)
            return (true, null);

        return (false,
            $"Live purge of {candidateRows:N0} rows exceeds the '{DisplayName}' plan limit of {MaxRowsPerLivePurge:N0} rows per run. Upgrade to Pro or Enterprise for unlimited rows.");
    }
}
