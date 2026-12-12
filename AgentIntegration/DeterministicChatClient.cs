using System.Text.Json;
using Microsoft.Extensions.AI;

namespace LLMSensitiveDataGoverance.AgentIntegration;

public sealed class DeterministicChatClient : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var payload = JsonDocument.Parse(messages.Last().Text);
        var documents = payload.RootElement.GetProperty("documents").EnumerateArray()
            .Select(d => d.GetString()).ToArray();
        var text = documents.Length == 0 ? "Mock response: no documents supplied."
            : $"Mock summary: {string.Join(" | ", documents)}";
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text)));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Uninspected streaming output is not supported.");

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}
