# Agent integration

The default example uses the official `IChatClient` abstraction with a deterministic local implementation.

```powershell
dotnet run --project .\examples\AgentIntegration -c Release
```

```csharp
services.AddSensitivityLabelServices(catalog).AddAgentIntegration();
var generator = serviceProvider.GetRequiredService<GovernedGenerationService>();
var result = await generator.GenerateAsync(request, cancellationToken);
```

The host must construct `request.Access`, prompt/source labels and trust flags from verified context. Authorize source access before retrieving protected content; this library cannot enforce a source system's ACL or Microsoft VIEW/EXTRACT usage rights. Do not send source labels or identity assertions directly from an untrusted client.

## Optional Azure adapter

Azure dependencies belong to the separate `AzureIntegration` project, not Core. The CLI must be explicitly instructed to use `azure`; the default remains `mock`, even when credentials exist.

```powershell
$env:AZURE_OPENAI_ENDPOINT = "https://YOUR-RESOURCE.openai.azure.com/"
$env:AZURE_OPENAI_DEPLOYMENT = "YOUR-DEPLOYMENT"
# Prefer your existing Entra developer identity / managed identity.
# If an API key is required, set AZURE_OPENAI_API_KEY outside source control.
dotnet run --project CLI -c Release -- generate --provider azure --request .\examples\Requests\public.json
```

This is an optional paid network request; **do not run it during the default demo or CI**. Use only synthetic content for this reference implementation. A missing/invalid configuration fails rather than falling back to mock. Deployment/model names are configuration, not hardcoded model recommendations.

The shipped labels restrict internal/confidential data to the mock provider. Merely choosing Azure does not change policy. Do not loosen a policy just to get a cloud call working.

Azure initialization, SDK transport and failure handling are tested offline. No live model capability, factual quality, price, latency or tenant integration has been verified. A real evaluation requires an explicitly authorized deployment and separately reported results.

## Data processing boundaries

The adapter uses nonstreaming generation with finite retries and cancellation. The governed service applies an overall deadline and checks the complete output before release. It does not use server-side conversations, stored completions, Files, vector stores or fine-tuning.

Cloud processing can still involve abuse monitoring and different data residency behavior by deployment type. Read the [Azure privacy documentation](https://learn.microsoft.com/en-us/azure/foundry/responsible-ai/openai/data-privacy) and your contractual/tenant settings; no-training promises are not zero-retention promises.

No hosted tools or retrieval agent are enabled. Documents are serialized as data, and deterministic policy executes outside the model. Prompt instructions are not treated as an authorization control.
