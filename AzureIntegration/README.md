# Optional Azure OpenAI adapter

This isolated .NET 10 project implements the existing `IChatClient` contract with
the official Azure OpenAI SDK. It does not modify the policy engine or enable a
live provider by default.

## Host integration

Reference `LLMSensitiveDataGoverance.AzureIntegration.csproj` and use:

```csharp
using LLMSensitiveDataGoverance.AgentIntegration;
using LLMSensitiveDataGoverance.AzureIntegration;

using var client = AzureChatClientFactory.CreateFromEnvironment();
var generation = new GovernedGenerationService(policy, client, "azure");
var result = await generation.GenerateAsync(request, cancellationToken);
```

The host must supply its trusted `policy` and `request`, manage the client lifetime,
and keep all model output behind `GovernedGenerationService`. The parent application
must separately add this project and its tests to the solution and opt in through
its CLI/provider selection.

Required environment variables:

- `AZURE_OPENAI_ENDPOINT`: absolute HTTPS service root, such as
  `https://your-resource.openai.azure.com/`. Credentials, paths other than `/`,
  query strings, and fragments are rejected.
- `AZURE_OPENAI_DEPLOYMENT`: explicit Azure deployment name, not a model alias
  selected by this adapter.

Authentication uses `DefaultAzureCredential` when `AZURE_OPENAI_API_KEY` is absent
or blank. A nonblank API key explicitly selects API-key authentication. No
credential acquisition occurs until configuration validates; SDK credential acquisition
is deferred until a request. Configure Azure identity access and least privilege
in the host environment.

## Public API and transport injection

Namespace: `LLMSensitiveDataGoverance.AzureIntegration`.

- `AzureChatClientFactory.CreateFromEnvironment()` returns `IChatClient`.
- `AzureChatClientFactory.Create(AzureChatClientOptions options,
  HttpClient? httpClient = null, TokenCredential? credential = null)` returns
  `IChatClient`. An explicit credential and API key are mutually exclusive.
- `AzureChatClientOptions` has required `string Endpoint` and `string Deployment`,
  optional `string? ApiKey`, `TimeSpan RequestTimeout` (default 30 seconds; positive,
  at most five minutes), and `int MaxRetries` (default 2; range 0–3).
- `AzureChatClientOptions.FromEnvironment(Func<string, string?>? readEnvironment = null)`
  supports deterministic configuration tests without process-environment mutation.

An injected `HttpClient` remains owned by its caller. Offline callers must provide
a fake message handler and an explicit dummy API key or fake `TokenCredential`.
Omitting both authentication inputs selects the real default credential chain;
offline tests never do that. Host-supplied HTTP handlers and credentials are trusted
dependencies and must not log request content, endpoints, or secrets.

## Safety and scope

- Only nonstreaming chat completions are exposed. Streaming throws
  `NotSupportedException` before any HTTP request.
- Requests explicitly set `store: false`. There are no stored-completion,
  conversation, thread, file, vector-store, or responses API operations.
- Per-call options allow only `MaxOutputTokens`, `Temperature`, and `TopP`.
  Raw representation factories, additional properties, model overrides, tools,
  and conversation options are not forwarded. `GetService` does not expose
  the underlying SDK client.
- SDK logging, message/content logging, and distributed tracing are disabled.
  The adapter itself performs no logging.
- Known SDK, identity, transport, timeout, and response JSON errors become a
  fixed-message `ModelProviderException` without an inner exception. Caller
  cancellation remains cancellation. An adapter deadline becomes a sanitized
  `TimeoutException`; governance denies it as `ProviderFailed`.
- The request deadline bounds the complete operation, including retries.
  Governance additionally enforces its own 30-second deadline; expiration of
  that outer token is reported by governance as `Cancelled`.

This adapter is not a replacement for content governance, authentication of the
host access context, Azure resource configuration, or Azure service-side data
retention controls. `store: false` is not a promise of zero service-side retention.

## Dependencies and offline validation

Direct adapter packages: `Azure.AI.OpenAI` **2.1.0**, `Azure.Identity` **1.21.0**,
and `Microsoft.Extensions.AI.OpenAI` **11.1.0**. The project reuses
`AgentIntegration` and its `Microsoft.Extensions.AI.Abstractions` **11.1.0** contract.
The stable AI adapter resolves `OpenAI` **2.15.0** and `System.ClientModel` **1.10.0**.

Test packages: `Microsoft.NET.Test.Sdk` **17.14.1**, `xunit` **2.9.3**, and
`xunit.runner.visualstudio` **3.1.5**.

From the repository root with .NET SDK 10.0.405 available:

```powershell
dotnet test tests\AzureIntegration.Tests\AzureIntegration.Tests.csproj
```

Tests use the real SDK serialization pipeline with an in-memory
`HttpMessageHandler`, a reserved `.invalid` endpoint, and explicit fake credentials.
They never discover real credentials or contact a service. They cover redacted
prompt/documents, deployment routing, disabled storage and unsafe overrides,
output governance, preflight denials, cancellation, deadline enforcement, bounded
retries, sanitized provider/identity/transport/JSON errors, and invalid configuration.
Live Azure model compatibility and resource permissions are not verified.
