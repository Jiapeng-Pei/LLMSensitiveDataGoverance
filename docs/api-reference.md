# API reference

The modernized API deliberately replaces the unbuildable prototype surface. See [migration](migration.md).

## Core

Namespace: `LLMSensitiveDataGoverance.Core.Models`.

- `SensitivityLabel`: local label ID, name, integer priority, activation and policy constraints.
- `ExternalLabelMapping`: trusted tenant/label/file-scope mapping into a local label.
- `LabelConfiguration`: policy version, detector label mappings, labels and external mappings.
- `AccessContext`: host-verified groups and declared purpose; not an authentication mechanism.
- `GroundingData(Content, Source, LabelId, IsTrusted)`: source text and host-provided provenance.
- `GenerationRequest(Prompt, PromptLabelId, IsPromptTrusted, Sources, Access)`: all input required for generation policy.
- `Finding`: type, span, suggested label and redaction eligibility; no matched text.
- `PolicyDecision`: Allow/Redact/Deny, reason, effective label, permitted content and finding types.
- `GenerationResult`: decision, reason, label, provider, per-request invocation count, permitted content and audit metadata.

Namespace: `LLMSensitiveDataGoverance.Core.Services`.

```csharp
var catalog = LabelCatalog.Load("config\\labels.json");
var policy = new GovernancePolicy(catalog, new ContentDetector(catalog));
var decision = policy.Evaluate(
    "Contact demo.person@example.com.", "public", true, "demo",
    new AccessContext(["employees"], "demo"), "mock");
```

`SafeContent` is null for denied decisions. Calling `ContentDetector` alone is detection, not authorization. `LabelCatalog.Find` and `Labels` return defensive copies; unknown IDs return null. `IExternalLabelResolver` resolves only explicit trusted mappings.

`EncryptionService` is a disposable local AES-GCM utility with a mandatory externally supplied key. It is not automatically used to protect generated responses or Microsoft files.

## Agent integration

`GovernedGenerationService(GovernancePolicy, IChatClient, string provider)` accepts `mock` or `azure`.

`GenerateAsync(GenerationRequest, CancellationToken)` checks prompt and all documents before calling the provider, then checks the buffered response. It returns explicit failure reasons rather than Public/Internal fallbacks. Cancellation returns Deny/Cancelled; known provider failures return Deny/ProviderFailed. `ProviderCalls` counts logical generation invocations, not SDK retry HTTP attempts.

`DeterministicChatClient` implements the official `Microsoft.Extensions.AI.IChatClient` interface. It produces a deterministic joined summary of permitted documents, not a language-model-quality answer. Streaming is unsupported because uninspected tokens must not be released.

DI registration extensions live under `LLMSensitiveDataGoverance.AgentIntegration.Extensions`:

```csharp
services.AddSensitivityLabelServices(catalog).AddAgentIntegration();
```

The default registration is offline-only. To opt into Azure, explicitly construct the governed service using the separate Azure adapter; no environment variable automatically changes the default provider.
