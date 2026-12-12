using System.Text.Json;
using LLMSensitiveDataGoverance.AgentIntegration;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using Microsoft.Extensions.AI;

namespace Governance.Tests;

internal static class Fixtures
{
    public const string TenantId = "11111111-1111-4111-8111-111111111111";
    public const string ExternalLabelId = "22222222-2222-4222-8222-222222222222";

    public static LabelConfiguration Configuration() => new()
    {
        Version = "test-policy",
        PersonalDataLabelId = "confidential",
        RestrictedDataLabelId = "restricted",
        Labels =
        [
            new() { Id = "public", Name = "Public", Priority = 3 },
            new() { Id = "internal", Name = "Internal", Priority = 17, AllowedGroups = ["employees"], AllowedProviders = ["mock"] },
            new()
            {
                Id = "confidential", Name = "Confidential", Priority = 91,
                AllowedGroups = ["employees"], AllowedPurposes = ["demo", "summarize"], AllowedProviders = ["mock"]
            },
            new() { Id = "restricted", Name = "Restricted", Priority = 900, PreventGrounding = true }
        ],
        ExternalMappings =
        [
            new() { TenantId = TenantId, LabelId = ExternalLabelId, LocalLabelId = "confidential" }
        ]
    };

    public static LabelCatalog Catalog() => new(Configuration());

    public static LabelConfiguration WithLabel(SensitivityLabel replacement)
    {
        var configuration = Configuration();
        return configuration with
        {
            Labels = configuration.Labels.Where(label => label.Id != replacement.Id).Append(replacement).ToArray()
        };
    }

    public static GovernancePolicy Policy(LabelConfiguration? configuration = null)
    {
        var catalog = configuration is null ? Catalog() : new LabelCatalog(configuration);
        return new(catalog, new ContentDetector(catalog));
    }

    public static GenerationRequest Request(params GroundingData[] sources) =>
        new("Summarize the supplied documents.", "public", true, sources, new(["employees"], "summarize"));

    public static GroundingData Source(string content = "The launch is Monday.", string label = "public") =>
        new(content, "fixture", label, true);

    public static GovernedGenerationService Service(RecordingChatClient client, LabelConfiguration? configuration = null) =>
        new(Policy(configuration), client, "mock");

    public static string Json<T>(T value) => JsonSerializer.Serialize(value, LabelCatalog.JsonOptions);
}

internal sealed class RecordingChatClient : IChatClient
{
    public List<ChatMessage[]> Calls { get; } = [];
    public string Response { get; init; } = "The synthetic summary is ready.";
    public Exception? Failure { get; init; }
    public Action<CancellationToken>? OnCall { get; init; }
    public CancellationToken LastToken { get; private set; }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Calls.Add(messages.ToArray());
        LastToken = cancellationToken;
        OnCall?.Invoke(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (Failure is not null)
            return Task.FromException<ChatResponse>(Failure);
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Response)));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Streaming is not supported by this fixture.");

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}
