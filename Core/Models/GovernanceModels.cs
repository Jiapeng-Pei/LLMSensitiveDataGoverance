namespace LLMSensitiveDataGoverance.Core.Models;

public enum PolicyAction { Allow, Redact, Deny }

public sealed record SensitivityLabel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int Priority { get; init; }
    public bool IsActive { get; init; } = true;
    public bool PreventGrounding { get; init; }
    public bool RequireFileProtection { get; init; }
    public string[] AllowedGroups { get; init; } = [];
    public string[] AllowedPurposes { get; init; } = [];
    public string[] AllowedProviders { get; init; } = [];
    public string[] AllowedSources { get; init; } = [];
}

public sealed record ExternalLabelMapping
{
    public required string TenantId { get; init; }
    public required string LabelId { get; init; }
    public required string LocalLabelId { get; init; }
    public string Scope { get; init; } = "file";
}

public sealed record LabelConfiguration
{
    public string Version { get; init; } = "2";
    public required string PersonalDataLabelId { get; init; }
    public required string RestrictedDataLabelId { get; init; }
    public required SensitivityLabel[] Labels { get; init; }
    public ExternalLabelMapping[] ExternalMappings { get; init; } = [];
}

// Only the trusted host may construct this context; it is not an authentication mechanism.
public sealed record AccessContext(string[] Groups, string Purpose);

public sealed record GroundingData(
    string Content,
    string Source,
    string? LabelId,
    bool IsTrusted = false);

public sealed record GenerationRequest(
    string Prompt,
    string? PromptLabelId,
    bool IsPromptTrusted,
    IReadOnlyList<GroundingData> Sources,
    AccessContext Access);

public sealed record Finding(string Type, int Start, int Length, string SuggestedLabelId, bool CanRedact);

public sealed record PolicyDecision(
    PolicyAction Action,
    string Reason,
    SensitivityLabel? Label,
    string? SafeContent,
    IReadOnlyList<string> FindingTypes);

public sealed record AuditEvent(
    string CorrelationId,
    string PolicyVersion,
    string Stage,
    PolicyAction Action,
    string Reason,
    string? LabelId,
    IReadOnlyList<string> FindingTypes);

public sealed record GenerationResult(
    PolicyAction Decision,
    string Reason,
    string? LabelId,
    string Provider,
    int ProviderCalls,
    string? Content,
    IReadOnlyList<AuditEvent> Audit);

public sealed class GovernanceException(string message) : Exception(message);
