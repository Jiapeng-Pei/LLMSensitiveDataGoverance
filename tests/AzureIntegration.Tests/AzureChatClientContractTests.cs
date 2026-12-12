using System.Net;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using LLMSensitiveDataGoverance.AgentIntegration;
using LLMSensitiveDataGoverance.AzureIntegration;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using Microsoft.Extensions.AI;
using Xunit;

namespace AzureIntegration.Tests;

public sealed class AzureChatClientContractTests
{
    [Fact]
    public async Task GovernanceSendsOnlyRedactedMaterialsToConfiguredDeployment()
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(Completion("Safe answer.")));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);
        var result = await Service(client).GenerateAsync(Request(
            "Contact prompt.person@example.test",
            [new("Document owner: source.person@example.test", "file", "public", true)]));

        Assert.Equal(PolicyAction.Redact, result.Decision);
        Assert.Equal(1, result.ProviderCalls);
        var sent = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, sent.Method);
        Assert.Equal("https", sent.Uri.Scheme);
        Assert.Equal("offline.invalid", sent.Uri.Host);
        Assert.Equal("/openai/deployments/offline-deployment/chat/completions", sent.Uri.AbsolutePath);
        Assert.Contains("api-version=", sent.Uri.Query, StringComparison.Ordinal);
        Assert.Equal("offline-test-key", sent.ApiKey);
        using var payload = JsonDocument.Parse(sent.Body);
        var root = payload.RootElement;
        Assert.False(root.GetProperty("store").GetBoolean());
        Assert.False(root.TryGetProperty("stream", out var stream) && stream.GetBoolean());
        Assert.Equal(2048, root.GetProperty("max_completion_tokens").GetInt32());
        var messages = root.GetProperty("messages");
        Assert.Equal(2, messages.GetArrayLength());
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Equal("user", messages[1].GetProperty("role").GetString());
        using var material = JsonDocument.Parse(messages[1].GetProperty("content").GetString()!);
        Assert.Equal("Contact [REDACTED]", material.RootElement.GetProperty("prompt").GetString());
        Assert.Equal("Document owner: [REDACTED]", material.RootElement.GetProperty("documents")[0].GetString());
        Assert.DoesNotContain("prompt.person", sent.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("source.person", sent.Body, StringComparison.Ordinal);
        Assert.Equal("Safe answer.", result.Content);
    }

    [Fact]
    public async Task UnsafeOptionsCannotEnableStorageOrOverrideDeployment()
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(Completion("Safe answer.")));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);
        var rawFactoryCalled = false;
        var options = new ChatOptions
        {
            ModelId = "untrusted-deployment",
            ConversationId = "untrusted-conversation",
            AdditionalProperties = new() { ["store"] = true },
            RawRepresentationFactory = _ =>
            {
                rawFactoryCalled = true;
                return new OpenAI.Chat.ChatCompletionOptions { StoredOutputEnabled = true };
            }
        };
        await client.GetResponseAsync([new(ChatRole.User, "Safe prompt.")], options);

        Assert.False(rawFactoryCalled);
        var sent = Assert.Single(handler.Requests);
        Assert.Contains("/offline-deployment/", sent.Uri.AbsolutePath, StringComparison.Ordinal);
        using var payload = JsonDocument.Parse(sent.Body);
        Assert.False(payload.RootElement.GetProperty("store").GetBoolean());
        Assert.DoesNotContain("untrusted", sent.Body, StringComparison.Ordinal);
        Assert.Null(client.GetService(typeof(OpenAI.Chat.ChatClient)));
        Assert.Same(client, client.GetService(typeof(IChatClient)));
        Assert.Null(client.GetService(typeof(IChatClient), "other"));
    }

    [Fact]
    public async Task PolicyDenialNeverInvokesTransport()
    {
        using var handler = new FakeHandler((_, _) => throw new InvalidOperationException("Transport must not run."));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);

        var result = await Service(client).GenerateAsync(Request("Restricted: 123-45-6789"));

        Assert.Equal(PolicyAction.Deny, result.Decision);
        Assert.Equal(0, result.ProviderCalls);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("Contact answer.person@example.test", PolicyAction.Redact, "Contact [REDACTED]")]
    [InlineData("Restricted: 123-45-6789", PolicyAction.Deny, null)]
    public async Task SdkOutputStillPassesThroughGovernance(string answer, PolicyAction decision, string? content)
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(Completion(answer)));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);

        var result = await Service(client).GenerateAsync(Request());

        Assert.Equal(decision, result.Decision);
        Assert.Equal(content, result.Content);
        Assert.Single(handler.Requests);
        Assert.Contains(result.Audit, audit => audit.Stage == "output");
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(500)]
    public async Task SdkHttpErrorsAreSanitizedAndFailClosed(int status)
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(Error(status)));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);

        var exception = await Assert.ThrowsAsync<ModelProviderException>(() =>
            client.GetResponseAsync([new(ChatRole.User, "Safe prompt.")]));
        Assert.Equal("Azure OpenAI request failed.", exception.Message);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("sensitive-provider-detail", exception.ToString(), StringComparison.Ordinal);

        var result = await Service(client).GenerateAsync(Request());
        Assert.Equal(PolicyAction.Deny, result.Decision);
        Assert.Equal("ProviderFailed", result.Reason);
        Assert.Null(result.Content);
        Assert.Equal(1, result.ProviderCalls);
        Assert.All(result.Audit, audit =>
            Assert.DoesNotContain("sensitive-provider-detail", JsonSerializer.Serialize(audit), StringComparison.Ordinal));
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task TransportExceptionsAreSanitized()
    {
        using var handler = new FakeHandler((_, _) => throw new HttpRequestException("sensitive-provider-detail"));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);

        var exception = await Assert.ThrowsAsync<ModelProviderException>(() =>
            client.GetResponseAsync([new(ChatRole.User, "Safe prompt.")]));

        Assert.Equal("Azure OpenAI request failed.", exception.Message);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("sensitive-provider-detail", exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MalformedProviderJsonIsSanitizedAndFailsClosed()
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("sensitive-provider-detail", Encoding.UTF8, "application/json")
        }));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);

        var exception = await Assert.ThrowsAsync<ModelProviderException>(() =>
            client.GetResponseAsync([new(ChatRole.User, "Safe prompt.")]));
        var result = await Service(client).GenerateAsync(Request());

        Assert.Equal("Azure OpenAI request failed.", exception.Message);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("sensitive-provider-detail", exception.ToString(), StringComparison.Ordinal);
        Assert.Equal("ProviderFailed", result.Reason);
        Assert.Equal(PolicyAction.Deny, result.Decision);
        Assert.Null(result.Content);
    }

    [Fact]
    public async Task ExplicitCredentialUsesAzureScopeWithoutCredentialDiscovery()
    {
        var credential = new FakeCredential();
        using var handler = new FakeHandler((_, _) => Task.FromResult(Completion("Safe answer.")));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(apiKey: null), http, credential);
        Assert.Equal(0, credential.Calls);

        var response = await client.GetResponseAsync([new(ChatRole.User, "Safe prompt.")]);

        Assert.Equal("Safe answer.", response.Text);
        Assert.True(credential.Calls > 0);
        Assert.Contains("https://cognitiveservices.azure.com/.default", credential.Scopes);
        var request = Assert.Single(handler.Requests);
        Assert.Null(request.ApiKey);
        Assert.Equal("Bearer offline-test-token", request.Authorization);
    }

    [Theory]
    [InlineData("{\"choices\":[]}")]
    [InlineData("{}")]
    [InlineData("{\"choices\":[{}]}")]
    [InlineData("{\"choices\":[null]}")]
    [InlineData("{\"choices\":[{\"index\":0,\"message\":null,\"finish_reason\":\"stop\"}]}")]
    [InlineData("{\"choices\":[{\"index\":0,\"message\":{\"role\":\"assistant\",\"content\":\"Safe answer.\"},\"finish_reason\":\"private.person@example.test\"}]}")]
    public async Task InvalidProviderResponseShapesAreSanitizedAndFailClosed(string json)
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        }));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);

        var exception = await Assert.ThrowsAsync<ModelProviderException>(() =>
            client.GetResponseAsync([new(ChatRole.User, "Safe prompt.")]));
        var result = await Service(client).GenerateAsync(Request());

        Assert.Equal("Azure OpenAI request failed.", exception.Message);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("private.person", exception.ToString(), StringComparison.Ordinal);
        Assert.Equal(PolicyAction.Deny, result.Decision);
        Assert.Equal("ProviderFailed", result.Reason);
        Assert.Null(result.Content);
        Assert.DoesNotContain("private.person", JsonSerializer.Serialize(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CredentialErrorsAreSanitizedWithoutHttpTraffic()
    {
        var credential = new FakeCredential(fail: true);
        using var handler = new FakeHandler((_, _) => throw new InvalidOperationException("Transport must not run."));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(apiKey: null), http, credential);

        var exception = await Assert.ThrowsAsync<ModelProviderException>(() =>
            client.GetResponseAsync([new(ChatRole.User, "Safe prompt.")]));

        Assert.Equal("Azure OpenAI request failed.", exception.Message);
        Assert.Null(exception.InnerException);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task TransientRetriesAreFinite()
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(Error(503)));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(maxRetries: 1), http);

        var result = await Service(client).GenerateAsync(Request());

        Assert.Equal("ProviderFailed", result.Reason);
        Assert.Equal(1, result.ProviderCalls);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task AlreadyCancelledRequestNeverInvokesTransport()
    {
        using var handler = new FakeHandler((_, _) => throw new InvalidOperationException("Transport must not run."));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.GetResponseAsync([new(ChatRole.User, "Safe prompt.")], cancellationToken: cancellation.Token));
        var result = await Service(client).GenerateAsync(Request(), cancellation.Token);

        Assert.Equal("Cancelled", result.Reason);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task InFlightCancellationReachesTransportAndGovernance()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transportCancelled = false;
        using var handler = new FakeHandler(async (_, token) =>
        {
            started.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException)
            {
                transportCancelled = true;
                throw;
            }
            return Completion("Unreachable.");
        });
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);
        using var cancellation = new CancellationTokenSource();
        var generation = Service(client).GenerateAsync(Request(), cancellation.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        cancellation.Cancel();
        var result = await generation.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("Cancelled", result.Reason);
        Assert.Equal(PolicyAction.Deny, result.Decision);
        Assert.True(transportCancelled);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task AdapterDeadlineBoundsWholeRequestAndFailsClosed()
    {
        using var handler = new FakeHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return Completion("Unreachable.");
        });
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(
            Options(timeout: TimeSpan.FromMilliseconds(150)), http);

        var result = await Service(client).GenerateAsync(Request()).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(PolicyAction.Deny, result.Decision);
        Assert.Equal("ProviderFailed", result.Reason);
        Assert.Null(result.Content);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public void StreamingIsRejectedWithoutTransport()
    {
        using var handler = new FakeHandler((_, _) => throw new InvalidOperationException("Transport must not run."));
        using var http = new HttpClient(handler);
        using var client = AzureChatClientFactory.Create(Options(), http);

        Assert.Throws<NotSupportedException>(() =>
            client.GetStreamingResponseAsync([new(ChatRole.User, "Safe prompt.")]));
        Assert.Empty(handler.Requests);
    }

    private static AzureChatClientOptions Options(
        string? apiKey = "offline-test-key", int maxRetries = 0, TimeSpan? timeout = null) => new()
        {
            Endpoint = "https://offline.invalid",
            Deployment = "offline-deployment",
            ApiKey = apiKey,
            MaxRetries = maxRetries,
            RequestTimeout = timeout ?? TimeSpan.FromSeconds(10)
        };

    private static GenerationRequest Request(string prompt = "Safe prompt.", GroundingData[]? sources = null) =>
        new(prompt, "public", true, sources ?? [], new([], "test"));

    private static GovernedGenerationService Service(IChatClient client)
    {
        var catalog = new LabelCatalog(new LabelConfiguration
        {
            PersonalDataLabelId = "personal",
            RestrictedDataLabelId = "restricted",
            Labels =
            [
                new() { Id = "public", Name = "Public", Priority = 0 },
                new() { Id = "personal", Name = "Personal", Priority = 1 },
                new() { Id = "restricted", Name = "Restricted", Priority = 2, PreventGrounding = true }
            ]
        });
        return new(new GovernancePolicy(catalog, new ContentDetector(catalog)), client, "azure");
    }

    private static HttpResponseMessage Completion(string text) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new
        {
            id = "chatcmpl-offline",
            @object = "chat.completion",
            created = 1700000000,
            model = "offline-model",
            choices = new[]
            {
                new { index = 0, message = new { role = "assistant", content = text }, finish_reason = "stop" }
            },
            usage = new { prompt_tokens = 10, completion_tokens = 5, total_tokens = 15 }
        }), Encoding.UTF8, "application/json")
    };

    private static HttpResponseMessage Error(int status)
    {
        var response = new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = new StringContent(
                """{"error":{"code":"offline_error","message":"sensitive-provider-detail"}}""",
                Encoding.UTF8, "application/json")
        };
        response.Headers.TryAddWithoutValidation("retry-after-ms", "1");
        return response;
    }

    private sealed record CapturedRequest(
        HttpMethod Method, Uri Uri, string Body, string? ApiKey, string? Authorization);

    private sealed class FakeHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<CapturedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new(request.Method, request.RequestUri!,
                request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken),
                request.Headers.TryGetValues("api-key", out var keys) ? keys.Single() : null,
                request.Headers.Authorization?.ToString()));
            return await respond(request, cancellationToken);
        }
    }

    private sealed class FakeCredential(bool fail = false) : TokenCredential
    {
        public int Calls { get; private set; }
        public string[] Scopes { get; private set; } = [];

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            Scopes = requestContext.Scopes;
            if (fail)
                throw new AuthenticationFailedException("sensitive-provider-detail");
            return new("offline-test-token", DateTimeOffset.UtcNow.AddHours(1));
        }

        public override ValueTask<AccessToken> GetTokenAsync(
            TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
