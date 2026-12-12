using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using Xunit;

namespace Governance.Tests;

public sealed class LabelCatalogTests
{
    public static TheoryData<string, Func<LabelConfiguration, LabelConfiguration>> InvalidConfigurations => new()
    {
        { "duplicate identifier", config => config with { Labels = [.. config.Labels, config.Labels[0] with { Priority = 1000 }] } },
        { "duplicate priority", config => config with { Labels = [.. config.Labels, config.Labels[0] with { Id = "other" }] } },
        { "negative priority", config => Fixtures.WithLabel(config.Labels[0] with { Priority = -1 }) },
        { "invalid identifier", config => Fixtures.WithLabel(config.Labels[0] with { Id = "invalid identifier" }) },
        { "missing name", config => Fixtures.WithLabel(config.Labels[0] with { Name = " " }) },
        { "empty version", config => config with { Version = " " } },
        { "empty labels", config => config with { Labels = [] } },
        { "unknown detection label", config => config with { PersonalDataLabelId = "missing" } },
        { "unordered detection labels", config => config with { PersonalDataLabelId = "restricted" } },
        { "inactive detection label", config => Fixtures.WithLabel(config.Labels[2] with { IsActive = false }) },
        { "unblocked restricted label", config => Fixtures.WithLabel(config.Labels[3] with { PreventGrounding = false }) },
        { "blank group", config => Fixtures.WithLabel(config.Labels[0] with { AllowedGroups = [" "] }) },
        { "duplicate provider", config => Fixtures.WithLabel(config.Labels[0] with { AllowedProviders = ["mock", "mock"] }) },
        { "null sources", config => Fixtures.WithLabel(config.Labels[0] with { AllowedSources = null! }) },
        { "unknown mapping target", config => config with { ExternalMappings = [config.ExternalMappings[0] with { LocalLabelId = "missing" }] } },
        { "invalid mapping identity", config => config with { ExternalMappings = [config.ExternalMappings[0] with { TenantId = "invalid" }] } },
        { "invalid mapping scope", config => config with { ExternalMappings = [config.ExternalMappings[0] with { Scope = "message" }] } },
        { "duplicate normalized mapping", config => config with { ExternalMappings = [config.ExternalMappings[0], config.ExternalMappings[0] with { TenantId = Guid.Parse(Fixtures.TenantId).ToString("B") }] } }
    };

    [Theory]
    [MemberData(nameof(InvalidConfigurations))]
    public void Invalid_configuration_fails_closed(string scenario, Func<LabelConfiguration, LabelConfiguration> change)
    {
        _ = scenario;
        Assert.Throws<GovernanceException>(() => new LabelCatalog(change(Fixtures.Configuration())));
    }

    [Theory]
    [InlineData(false, "file", Fixtures.ExternalLabelId)]
    [InlineData(true, "message", Fixtures.ExternalLabelId)]
    [InlineData(true, "file", "33333333-3333-4333-8333-333333333333")]
    [InlineData(true, "file", "invalid")]
    public void External_mapping_requires_trust_known_identity_and_file_scope(bool trusted, string scope, string labelId)
    {
        Assert.Throws<GovernanceException>(() => Fixtures.Catalog().Resolve(Fixtures.TenantId, labelId, scope, trusted));
    }

    [Fact]
    public void Trusted_external_mapping_normalizes_guid_format_and_arbitrary_priorities_drive_inheritance()
    {
        var catalog = Fixtures.Catalog();

        Assert.Equal("confidential", catalog.Resolve(Guid.Parse(Fixtures.TenantId).ToString("B"),
            Fixtures.ExternalLabelId, "file", true));
        Assert.Equal("confidential", GovernancePolicy.Higher(catalog.Find("internal")!, catalog.Find("confidential")!).Id);
        Assert.Equal("confidential", GovernancePolicy.Higher(catalog.Find("confidential")!, catalog.Find("internal")!).Id);
    }

    [Fact]
    public void Catalog_snapshots_input_and_every_returned_label_array()
    {
        var config = Fixtures.Configuration();
        var catalog = new LabelCatalog(config);
        config.Labels[2].AllowedGroups[0] = "intruders";
        config.Labels[2] = config.Labels[2] with { Name = "Changed" };
        config.ExternalMappings[0] = config.ExternalMappings[0] with { LocalLabelId = "public" };
        catalog.Find("confidential")!.AllowedProviders[0] = "azure";
        catalog.Labels.Single(label => label.Id == "confidential").AllowedPurposes[0] = "exfiltrate";

        var label = catalog.Find("confidential")!;
        Assert.Equal("Confidential", label.Name);
        Assert.Equal(["employees"], label.AllowedGroups);
        Assert.Equal(["mock"], label.AllowedProviders);
        Assert.Equal(["demo", "summarize"], label.AllowedPurposes);
        Assert.Equal("confidential", catalog.Resolve(Fixtures.TenantId, Fixtures.ExternalLabelId, "file", true));
    }
}
