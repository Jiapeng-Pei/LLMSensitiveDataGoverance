using System.Text.Json;
using System.Text.Json.Serialization;
using LLMSensitiveDataGoverance.Core.Models;

namespace LLMSensitiveDataGoverance.Core.Services;

public interface IExternalLabelResolver
{
    string Resolve(string tenantId, string labelId, string scope, bool isTrusted);
}

public sealed class LabelCatalog : IExternalLabelResolver
{
    private readonly Dictionary<string, SensitivityLabel> labels;
    private readonly ExternalLabelMapping[] mappings;
    public string Version { get; }
    public string PersonalDataLabelId { get; }
    public string RestrictedDataLabelId { get; }
    public IReadOnlyCollection<SensitivityLabel> Labels => labels.Values.Select(Snapshot).ToArray();

    public static JsonSerializerOptions JsonOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public LabelCatalog(LabelConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (string.IsNullOrWhiteSpace(configuration.Version) ||
            configuration.Labels is not { Length: > 0 } ||
            configuration.ExternalMappings is null)
            throw new GovernanceException("Invalid label configuration.");

        labels = new(StringComparer.Ordinal);
        var priorities = new HashSet<int>();
        foreach (var label in configuration.Labels)
        {
            if (label is null || !IsIdentifier(label.Id) || string.IsNullOrWhiteSpace(label.Name) ||
                label.Priority < 0 || !priorities.Add(label.Priority) ||
                !ValidList(label.AllowedGroups) || !ValidList(label.AllowedPurposes) ||
                !ValidList(label.AllowedProviders) || !ValidList(label.AllowedSources) ||
                !labels.TryAdd(label.Id, Snapshot(label)))
                throw new GovernanceException("Invalid or duplicate label definition.");
        }

        PersonalDataLabelId = configuration.PersonalDataLabelId;
        RestrictedDataLabelId = configuration.RestrictedDataLabelId;
        if (Find(PersonalDataLabelId) is not { IsActive: true } personal ||
            Find(RestrictedDataLabelId) is not { IsActive: true } restricted ||
            personal.Priority >= restricted.Priority || !restricted.PreventGrounding)
            throw new GovernanceException("Detection label mappings must reference active, ordered labels; restricted data must be blocked.");

        mappings = configuration.ExternalMappings.ToArray();
        var keys = new HashSet<(string, string, string)>();
        foreach (var mapping in mappings)
        {
            if (mapping is null || !Guid.TryParse(mapping.TenantId, out _) ||
                !Guid.TryParse(mapping.LabelId, out _) || mapping.Scope != "file" ||
                Find(mapping.LocalLabelId) is not { IsActive: true } ||
                !keys.Add((NormalizeGuid(mapping.TenantId), NormalizeGuid(mapping.LabelId), mapping.Scope)))
                throw new GovernanceException("Invalid or duplicate external label mapping.");
        }
        Version = configuration.Version;
    }

    public static LabelCatalog Load(string path)
    {
        try
        {
            return new(JsonSerializer.Deserialize<LabelConfiguration>(File.ReadAllText(path), JsonOptions)
                ?? throw new GovernanceException("Label configuration is empty."));
        }
        catch (JsonException)
        {
            throw new GovernanceException("Label configuration is invalid JSON or uses an unsupported schema.");
        }
    }

    public SensitivityLabel? Find(string? id) =>
        id is not null && labels.TryGetValue(id, out var label) ? Snapshot(label) : null;

    public string Resolve(string tenantId, string labelId, string scope, bool isTrusted)
    {
        if (!isTrusted || !Guid.TryParse(tenantId, out _) || !Guid.TryParse(labelId, out _))
            throw new GovernanceException("External label identity is not trusted or valid.");
        return mappings.SingleOrDefault(m =>
            NormalizeGuid(m.TenantId) == NormalizeGuid(tenantId) &&
            NormalizeGuid(m.LabelId) == NormalizeGuid(labelId) && m.Scope == scope)?.LocalLabelId
            ?? throw new GovernanceException("External label has no configured mapping.");
    }

    private static string NormalizeGuid(string value) => Guid.Parse(value).ToString("D");
    private static bool IsIdentifier(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 80 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
    private static bool ValidList(string[]? values) =>
        values is not null && values.All(v => !string.IsNullOrWhiteSpace(v)) &&
        values.Distinct(StringComparer.Ordinal).Count() == values.Length;
    private static SensitivityLabel Snapshot(SensitivityLabel label) => label with
    {
        AllowedGroups = label.AllowedGroups.ToArray(),
        AllowedPurposes = label.AllowedPurposes.ToArray(),
        AllowedProviders = label.AllowedProviders.ToArray(),
        AllowedSources = label.AllowedSources.ToArray()
    };
}
