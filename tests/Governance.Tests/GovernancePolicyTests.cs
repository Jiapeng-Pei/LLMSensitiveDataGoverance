using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using Xunit;

namespace Governance.Tests;

public sealed class GovernancePolicyTests
{
    [Theory]
    [InlineData("The launch is Monday.", PolicyAction.Allow, "public", "PolicyAllowed")]
    [InlineData("Write alice@example.com.", PolicyAction.Redact, "confidential", "PersonalDataRedacted")]
    [InlineData("SSN 123-45-6789.", PolicyAction.Deny, "restricted", "GroundingBlocked")]
    [InlineData("Card 4111 1111 1111 1111.", PolicyAction.Deny, "restricted", "GroundingBlocked")]
    public void Patterns_can_elevate_but_never_downgrade_trusted_labels(
        string content, PolicyAction action, string label, string reason)
    {
        var result = Fixtures.Policy().Evaluate(content, "public", true, "fixture",
            new(["employees"], "summarize"), "mock");

        Assert.Equal(action, result.Action);
        Assert.Equal(label, result.Label?.Id);
        Assert.Equal(reason, result.Reason);
        if (action == PolicyAction.Deny)
            Assert.Null(result.SafeContent);
        else
            Assert.Equal(action == PolicyAction.Allow ? content : "Write [REDACTED].", result.SafeContent);
    }

    [Theory]
    [InlineData("group", "AccessDenied")]
    [InlineData("purpose", "PurposeDenied")]
    [InlineData("provider", "ProviderDenied")]
    [InlineData("source", "SourceDenied")]
    [InlineData("protection", "FileProtectionUnavailable")]
    [InlineData("grounding", "GroundingBlocked")]
    public void Every_label_restriction_is_enforced(string restriction, string reason)
    {
        var label = new SensitivityLabel { Id = "scoped", Name = "Scoped", Priority = 43 };
        label = restriction switch
        {
            "group" => label with { AllowedGroups = ["reviewers"] },
            "purpose" => label with { AllowedPurposes = ["review"] },
            "provider" => label with { AllowedProviders = ["azure"] },
            "source" => label with { AllowedSources = ["approved"] },
            "protection" => label with { RequireFileProtection = true },
            "grounding" => label with { PreventGrounding = true },
            _ => throw new InvalidOperationException("Unknown test restriction.")
        };
        var result = Fixtures.Policy(Fixtures.WithLabel(label)).Evaluate("Synthetic document.", "scoped", true,
            "fixture", new(["employees"], "summarize"), "mock");

        Assert.Equal(PolicyAction.Deny, result.Action);
        Assert.Equal(reason, result.Reason);
        Assert.Null(result.SafeContent);
    }

    [Fact]
    public void Matching_group_purpose_provider_and_source_allow_access_without_changing_label()
    {
        var label = new SensitivityLabel
        {
            Id = "scoped",
            Name = "Scoped",
            Priority = 43,
            AllowedGroups = ["reviewers"],
            AllowedPurposes = ["review"],
            AllowedProviders = ["mock"],
            AllowedSources = ["approved"]
        };
        var result = Fixtures.Policy(Fixtures.WithLabel(label)).Evaluate("Synthetic document.", "scoped", true,
            "approved", new(["employees", "reviewers"], "review"), "mock");

        Assert.Equal(PolicyAction.Allow, result.Action);
        Assert.Equal("scoped", result.Label?.Id);
        Assert.Equal("Synthetic document.", result.SafeContent);
    }

    [Theory]
    [InlineData(null, true, "UnknownOrInactiveLabel")]
    [InlineData("missing", true, "UnknownOrInactiveLabel")]
    [InlineData("inactive", true, "UnknownOrInactiveLabel")]
    [InlineData("public", false, "UntrustedLabel")]
    public void Unknown_untrusted_and_inactive_labels_are_not_assumed_public(string? label, bool trusted, string reason)
    {
        var config = Fixtures.WithLabel(new() { Id = "inactive", Name = "Inactive", Priority = 44, IsActive = false });
        var result = Fixtures.Policy(config).Evaluate("Ordinary text.", label, trusted,
            "fixture", new(["employees"], "summarize"), "mock");

        Assert.Equal(PolicyAction.Deny, result.Action);
        Assert.Equal(reason, result.Reason);
        Assert.Null(result.SafeContent);
    }

    [Fact]
    public void Higher_declared_label_does_not_bypass_lower_detected_label_authorization()
    {
        var config = Fixtures.WithLabel(new() { Id = "higher", Name = "Higher", Priority = 200 });
        var result = Fixtures.Policy(config).Evaluate("Contact alice@example.com.", "higher", true,
            "fixture", new(["guests"], "summarize"), "mock");

        Assert.Equal(PolicyAction.Deny, result.Action);
        Assert.Equal("AccessDenied", result.Reason);
        Assert.Null(result.SafeContent);
    }

    [Fact]
    public void Empty_content_and_invalid_access_context_are_denied()
    {
        var policy = Fixtures.Policy();
        Assert.Equal("EmptyContent", policy.Evaluate(" ", "public", true, "fixture", new([], "summarize"), "mock").Reason);
        Assert.Equal("InvalidAccessContext", policy.Evaluate("Text", "public", true, "fixture", new([], ""), "mock").Reason);
        Assert.Equal("InvalidAccessContext", policy.Evaluate("Text", "public", true, "fixture", new(null!, "summarize"), "mock").Reason);
    }
}
