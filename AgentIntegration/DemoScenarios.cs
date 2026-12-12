using LLMSensitiveDataGoverance.Core.Models;

namespace LLMSensitiveDataGoverance.AgentIntegration;

public sealed record DemoScenario(string Name, GenerationRequest Request,
    PolicyAction ExpectedDecision, string ExpectedLabel, int ExpectedCalls);

public static class DemoScenarios
{
    public static IReadOnlyList<DemoScenario> All { get; } =
    [
        new("public-allowed", Request(new GroundingData("The public launch is Monday.", "demo", "public", true)),
            PolicyAction.Allow, "public", 1),
        new("pii-redacted", Request(new GroundingData("Contact demo.person@example.com for the synthetic event.", "demo", "public", true)),
            PolicyAction.Redact, "confidential", 1),
        new("restricted-denied", Request(new GroundingData("Synthetic restricted planning document.", "demo", "restricted", true)),
            PolicyAction.Deny, "restricted", 0),
        new("mixed-label-inheritance", Request(
            new("The public launch is Monday.", "demo", "public", true),
            new("The internal rehearsal is Friday.", "demo", "internal", true)),
            PolicyAction.Allow, "internal", 1)
    ];

    private static GenerationRequest Request(params GroundingData[] sources) =>
        new("Summarize the supplied documents.", "public", true, sources, new(["employees"], "demo"));
}
