using LLMSensitiveDataGoverance.Core.Models;

namespace LLMSensitiveDataGoverance.Core.Services;

public sealed class GovernancePolicy(LabelCatalog catalog, IContentDetector detector)
{
    public LabelCatalog Catalog => catalog;

    public PolicyDecision Evaluate(
        string content, string? labelId, bool isTrusted, string source,
        AccessContext access, string provider)
    {
        if (string.IsNullOrWhiteSpace(content))
            return Deny("EmptyContent");
        if (!isTrusted)
            return Deny("UntrustedLabel");
        var label = catalog.Find(labelId);
        if (label is null || !label.IsActive)
            return Deny("UnknownOrInactiveLabel");
        if (access is null || access.Groups is null || string.IsNullOrWhiteSpace(access.Purpose))
            return Deny("InvalidAccessContext");

        var failure = CheckAccess(label, access, source, provider);
        if (failure is not null)
            return Deny(failure, label);

        var findings = detector.Detect(content);
        var types = findings.Select(f => f.Type).Distinct().Order().ToArray();
        foreach (var finding in findings)
        {
            var suggested = catalog.Find(finding.SuggestedLabelId);
            if (suggested is null || !suggested.IsActive)
                return Deny("InvalidDetectionLabel", label, types);
            failure = CheckAccess(suggested, access, source, provider);
            if (failure is not null)
                return Deny(failure, Higher(label, suggested), types);
            label = Higher(label, suggested);
        }
        if (findings.Any(f => !f.CanRedact))
            return Deny("RestrictedPattern", label, types);
        return new(findings.Count == 0 ? PolicyAction.Allow : PolicyAction.Redact,
            findings.Count == 0 ? "PolicyAllowed" : "PersonalDataRedacted",
            label, findings.Count == 0 ? content : ContentDetector.Redact(content, findings), types);
    }

    public static SensitivityLabel Higher(SensitivityLabel left, SensitivityLabel right) =>
        right.Priority > left.Priority ? right : left;

    private static string? CheckAccess(SensitivityLabel label, AccessContext access, string source, string provider)
    {
        if (label.PreventGrounding)
            return "GroundingBlocked";
        if (label.RequireFileProtection)
            return "FileProtectionUnavailable";
        if (label.AllowedGroups.Length > 0 && !label.AllowedGroups.Intersect(access.Groups, StringComparer.Ordinal).Any())
            return "AccessDenied";
        if (label.AllowedPurposes.Length > 0 && !label.AllowedPurposes.Contains(access.Purpose, StringComparer.Ordinal))
            return "PurposeDenied";
        if (label.AllowedProviders.Length > 0 && !label.AllowedProviders.Contains(provider, StringComparer.Ordinal))
            return "ProviderDenied";
        if (label.AllowedSources.Length > 0 && !label.AllowedSources.Contains(source, StringComparer.Ordinal))
            return "SourceDenied";
        return null;
    }

    private static PolicyDecision Deny(string reason, SensitivityLabel? label = null, string[]? types = null) =>
        new(PolicyAction.Deny, reason, label, null, types ?? []);
}
