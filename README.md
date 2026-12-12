# LLM Sensitive Data Governance

An **offline-first .NET 10 reference implementation** for governing data before and after LLM generation. It separates detection, trusted source labels, authorization, redaction, label inheritance, and audit metadata.

This is an independent project, not a Microsoft product or a compliance certification. Local labels and application policy are **not Microsoft Purview file protection**.

## Quick start

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then run these PowerShell commands:

```powershell
git clone https://github.com/Jiapeng-Pei/LLMSensitiveDataGoverance.git
Set-Location LLMSensitiveDataGoverance
dotnet build -c Release
dotnet test -c Release --no-build
dotnet run --project CLI -c Release --no-build -- demo
```

The demo needs **no credentials, tenant, model download, or network at runtime**. The first build restores NuGet packages. Every demo input is synthetic.

## Live, reproducible README demo

The `demo` command runs four scenarios and fails if a decision, label, or provider-call count differs from the expected result. The following results were captured from the working CLI, not a live cloud model:

| Scenario | Decision | Effective label | Provider calls |
| --- | --- | --- | --- |
| `public-allowed` | Allow | public | 1 |
| `pii-redacted` | Redact | confidential | 1 |
| `restricted-denied` | Deny | restricted | **0** |
| `mixed-label-inheritance` | Allow | internal | 1 |

Actual redacted response:

```json
{
  "scenario": "pii-redacted",
  "decision": "Redact",
  "reason": "PersonalDataRedacted",
  "labelId": "confidential",
  "provider": "mock",
  "providerCalls": 1,
  "content": "Mock summary: Contact [REDACTED] for the synthetic event."
}
```

Actual blocked response:

```json
{
  "scenario": "restricted-denied",
  "decision": "Deny",
  "reason": "GroundingBlocked",
  "labelId": "restricted",
  "provider": "mock",
  "providerCalls": 0,
  "content": null
}
```

### Trust and processing boundaries

```mermaid
flowchart TD
    H["Trusted host: verified identity, purpose, source labels"] --> I["Inspect prompt and every document"]
    I --> P{"Deterministic policy"}
    P -->|Deny| D["No provider call; no raw content in result"]
    P -->|Redact| R["Redact detected personal data"]
    P -->|Allow| B["Provider boundary"]
    R --> B
    B --> M["Default: local deterministic mock"]
    B -. "Explicit opt-in" .-> A["Optional Azure OpenAI"]
    M --> O["Buffer and inspect entire output"]
    A --> O
    O --> L["Preserve source label floor; raise or deny as needed"]
    L --> S["Safe result and content-free audit metadata"]
    D --> S
```

Unknown/untrusted labels, missing access context, and policy failures do not silently become Public. One unauthorized document rejects the entire request rather than silently dropping it. Authorization checks every source, not just the highest label. Generated output is checked even when no documents are supplied.

## Commands

```powershell
dotnet run --project CLI -c Release --no-build -- --help
dotnet run --project CLI -c Release --no-build -- validate
dotnet run --project CLI -c Release --no-build -- list-labels
dotnet run --project CLI -c Release --no-build -- classify --content "Contact demo.person@example.com."
dotnet run --project CLI -c Release --no-build -- generate --request .\examples\Requests\public.json
dotnet run --project CLI -c Release --no-build -- generate --request .\examples\Requests\restricted.json
dotnet run --project CLI -c Release --no-build -- evaluate
```

`classify` emits a **suggestion**, never an authorization or raw input. No detected pattern means `Unclassified`, not Public. Use exactly one of `--content` and `--file`. `generate` returns exit code **2** on a policy denial; invalid input/configuration returns a nonzero error. JSON output contains only permitted/redacted content.

Request files are **host-authored demo fixtures**. Editing `isTrusted` or `groups` does not authenticate anyone: production hosts must obtain these values from verified identity and source systems, not user JSON.

For custom labels, place the global option before the command:

```powershell
dotnet run --project CLI -c Release --no-build -- --config .\config\labels.json validate
```

## What is implemented?

| Capability | Status |
| --- | --- |
| Configurable local label IDs, priorities, access groups, purposes, providers and sources | Implemented |
| Pattern detection, pre-call authorization, redaction, post-generation checks | Implemented, limited detector coverage |
| Highest effective label inheritance without ignoring individual source permissions | Implemented |
| Content-free, in-memory audit events and explicit denial reasons | Implemented |
| Local authenticated encryption with a host-supplied key | Implemented utility; **not** rights management |
| Deterministic mock and reproducible synthetic evaluation | Implemented |
| Optional Azure OpenAI adapter | Offline contract-tested; live model quality not verified |
| Tenant/label/scope to local-label mapping | Offline only; trusted host must supply provenance |
| Actual Graph label read/write, MIP SDK file protection, RMS VIEW/EXTRACT enforcement | Not implemented |
| OS clipboard restrictions, DSPM console, full retention/deletion lifecycle | Not implemented |

The bundled Public/Internal/Confidential/Highly Confidential/Restricted names are **examples**, not Microsoft's mandatory taxonomy. Purview labels are tenant-defined. Displaying a label, encrypting bytes locally, and enforcing Microsoft usage rights are different capabilities.

## Evaluation and verification

`evaluate` reports per-sample finding-type micro precision/recall on [14 fixed synthetic fixtures](examples/Evaluation/synthetic.json), including English, Chinese and mixed-language input, punctuation and invalid checksums. These are small regression fixtures, **not production accuracy, exhaustive privacy detection, or evidence that a newer model performs better**. The mock measures policy behavior, not language-model quality.

Recorded fixture results: **9 true positives, 0 false positives, 0 false negatives; precision 1.0, recall 1.0**. This describes only these 14 deliberately small fixtures.

```powershell
dotnet format --verify-no-changes --no-restore
.\scripts\build.ps1
dotnet run --project .\examples\BasicUsage -c Release
dotnet run --project .\examples\AgentIntegration -c Release
```

The build script verifies nonzero test execution, formatting, configuration, demo and evaluation, then publishes the CLI to `artifacts\cli`. The same checks are configured for Windows and Linux CI; local verification does not imply the hosted workflow has already run.

Locally verified on Windows with an isolated .NET 10 SDK: Release build with zero warnings/errors, **229 passing tests** (182 governance/CLI/compatibility and 47 Azure offline contract cases), formatting, and the published CLI demo/evaluation. PowerShell scripts were syntax-checked; the build/test/format/publish commands were executed directly without changing the host's script execution policy.

## Optional Azure OpenAI

The default CLI never initializes Azure credentials. Cloud generation requires explicit `--provider azure` plus an endpoint and deployment; see the [agent integration guide](docs/agent-integration.md). No credentials are committed. The example policy allows internal/confidential data only with `mock`; switching providers does not bypass that restriction.

Do not equate "not used to train foundation models" with "never stored or reviewed." Deployment geography, abuse monitoring and stateful API settings have distinct implications. This demo does not use service-side threads, stored completions, uploaded files or vector stores.

## Design references

- [Purview sensitivity labels](https://learn.microsoft.com/en-us/purview/sensitivity-labels): customizable tenant labels, scope, priority, classification versus protection.
- [Purview controls for Copilot](https://learn.microsoft.com/en-us/purview/ai-m365-copilot): authorization, VIEW/EXTRACT rights, label inheritance, DLP and audit are separate controls.
- [Graph assignSensitivityLabel](https://learn.microsoft.com/en-us/graph/api/driveitem-assignsensitivitylabel?view=graph-rest-1.0): asynchronous, protected, potentially metered operations; not implemented here.
- [NIST AI 600-1](https://doi.org/10.6028/NIST.AI.600-1): privacy risk management, data minimization and evaluation.
- [Azure model data privacy](https://learn.microsoft.com/en-us/azure/foundry/responsible-ai/openai/data-privacy): processing, storage, deployment types and abuse monitoring.
- [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy): supported runtime selection.

Reviewed during modernization; check current product documentation before deploying. Regex detection can miss sensitive data; redaction is not guaranteed anonymization. Policy enforcement does not prevent arbitrary authorized data from being repeated by a model.

## Documentation

[Configuration and boundaries](docs/configuration.md) | [API](docs/api-reference.md) | [Agent integration](docs/agent-integration.md) | [CLI](docs/cli-reference.md) | [Migration](docs/migration.md)

Licensed under [MIT](LICENSE).
