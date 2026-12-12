using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.Json;
using Azure;
using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Identity;
using LLMSensitiveDataGoverance.AgentIntegration;
using Microsoft.Extensions.AI;
using ChatCompletionOptions = OpenAI.Chat.ChatCompletionOptions;

namespace LLMSensitiveDataGoverance.AzureIntegration;

public static class AzureChatClientFactory
{
    public static IChatClient CreateFromEnvironment() =>
        Create(AzureChatClientOptions.FromEnvironment());

    public static IChatClient Create(
        AzureChatClientOptions options,
        HttpClient? httpClient = null,
        TokenCredential? credential = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        var endpoint = options.Validate();
        if (credential is not null && options.ApiKey is not null)
            throw new ArgumentException("Specify either an API key or an explicit credential, not both.");

        var sdkOptions = new AzureOpenAIClientOptions
        {
            RetryPolicy = new ClientRetryPolicy(options.MaxRetries),
            NetworkTimeout = options.RequestTimeout,
            EnableDistributedTracing = false,
            ClientLoggingOptions = new ClientLoggingOptions
            {
                EnableLogging = false,
                EnableMessageLogging = false,
                EnableMessageContentLogging = false
            }
        };
        if (httpClient is not null)
            sdkOptions.Transport = new HttpClientPipelineTransport(httpClient);

        var client = options.ApiKey is not null
            ? new AzureOpenAIClient(endpoint, new ApiKeyCredential(options.ApiKey), sdkOptions)
            : new AzureOpenAIClient(endpoint, credential ?? CreateDefaultCredential(), sdkOptions);
        return new NonStreamingChatClient(
            client.GetChatClient(options.Deployment).AsIChatClient(), options.RequestTimeout);
    }

    private static DefaultAzureCredential CreateDefaultCredential() => new(new DefaultAzureCredentialOptions
    {
        Diagnostics =
        {
            IsLoggingEnabled = false,
            IsLoggingContentEnabled = false,
            IsDistributedTracingEnabled = false
        }
    });

    private sealed class NonStreamingChatClient(IChatClient inner, TimeSpan requestTimeout) : IChatClient
    {
        public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(requestTimeout);
            try
            {
                timeout.Token.ThrowIfCancellationRequested();
                // Allow-list options so raw SDK factories and additional properties cannot enable storage
                // or override the deployment selected by the trusted host.
                var safeOptions = new ChatOptions
                {
                    MaxOutputTokens = options?.MaxOutputTokens,
                    Temperature = options?.Temperature,
                    TopP = options?.TopP,
                    RawRepresentationFactory = _ => new ChatCompletionOptions { StoredOutputEnabled = false }
                };
                var response = await inner.GetResponseAsync(messages, safeOptions, timeout.Token).ConfigureAwait(false);
                timeout.Token.ThrowIfCancellationRequested();
                return response;
            }
            catch (OperationCanceledException)
            {
                if (cancellationToken.IsCancellationRequested)
                    throw new OperationCanceledException("Azure OpenAI request was cancelled.", cancellationToken);
                throw new TimeoutException("Azure OpenAI request timed out.");
            }
            catch (Exception exception) when (exception is ClientResultException or RequestFailedException
                or AuthenticationFailedException or HttpRequestException or TimeoutException or JsonException
                or ArgumentException or InvalidOperationException or FormatException or NotSupportedException
                or NullReferenceException)
            {
                throw new ModelProviderException("Azure OpenAI request failed.");
            }
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Uninspected streaming output is not supported.");

        public object? GetService(Type serviceType, object? serviceKey = null)
        {
            ArgumentNullException.ThrowIfNull(serviceType);
            return serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;
        }

        public void Dispose() => inner.Dispose();
    }
}
