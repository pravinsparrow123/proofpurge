using System;
using System.Collections.Generic;
using DataLifecycleEngine.Core.Config;
using DataLifecycleEngine.Core.Licensing;
using Xunit;

namespace DataLifecycleEngine.Tests;

public class PlanEntitlementsTests
{
    [Fact]
    public void CommunityPlan_EnforcesPolicyCountAzureAndRowLimits()
    {
        var community = PlanEntitlements.ForPlan("community");
        Assert.Equal(1, community.MaxPolicies);
        Assert.Equal(50_000, community.MaxRowsPerLivePurge);
        Assert.False(community.AllowAzureBlobStorage);
        Assert.False(community.AllowLinkedBlobColumns);
        Assert.False(community.AllowRemoteUiHost);

        var config = new RetentionConfiguration
        {
            StorageSink = new StorageSinkConfig { Type = "azure" },
            Policies = new List<RetentionPolicy>
            {
                new()
                {
                    Name = "p1",
                    LinkedBlobColumns = new List<LinkedBlobColumnConfig> { new() { Table = "Orders", PathColumn = "Pdf" } }
                },
                new() { Name = "p2" }
            }
        };

        var violations = community.ValidateConfiguration(config);
        Assert.Equal(3, violations.Count);

        var (dryAllowed, _) = community.CanPurgeRowCount(250_000, isDryRun: true);
        Assert.True(dryAllowed);

        var (liveAllowed, reason) = community.CanPurgeRowCount(250_000, isDryRun: false);
        Assert.False(liveAllowed);
        Assert.Contains("50,000", reason);
    }

    [Fact]
    public void ProAndEnterprisePlans_UnlockFeaturesAccordingToSignedLicense()
    {
        var (pub, priv) = LicenseGuard.GenerateKeyPair();

        var proToken = LicenseGuard.SignLicense(new LicensePayload
        {
            LicenseId = "LIC-PRO-001",
            Organization = "Acme Pro",
            Plan = "pro",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        }, priv);

        var proValidation = LicenseGuard.ValidateToken(proToken, pub, DateTime.UtcNow);
        var proEnt = PlanEntitlements.FromValidation(proValidation);

        Assert.True(proEnt.AllowAzureBlobStorage);
        Assert.True(proEnt.AllowLinkedBlobColumns);
        Assert.False(proEnt.AllowRemoteUiHost);
        Assert.Equal(10, proEnt.MaxPolicies);

        var entToken = LicenseGuard.SignLicense(new LicensePayload
        {
            LicenseId = "LIC-ENT-001",
            Organization = "Acme Enterprise",
            Plan = "enterprise",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        }, priv);

        var entValidation = LicenseGuard.ValidateToken(entToken, pub, DateTime.UtcNow);
        var ent = PlanEntitlements.FromValidation(entValidation);

        Assert.True(ent.AllowAzureBlobStorage);
        Assert.True(ent.AllowLinkedBlobColumns);
        Assert.True(ent.AllowRemoteUiHost);
        Assert.Equal(int.MaxValue, ent.MaxPolicies);
        Assert.True(ent.CanPurgeRowCount(10_000_000, isDryRun: false).Allowed);
    }
}
