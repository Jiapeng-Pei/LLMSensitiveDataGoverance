# Migration from the prototype

This modernization keeps C#, the repository/package spelling, Core/CLI/AgentIntegration boundaries and the useful classify/list-labels/validate commands. It does not preserve unsafe behavior or an unbuildable public API.

## Breaking changes

- Requires the .NET 10 SDK. A root solution and `global.json` replace undocumented build assumptions.
- The CLI project is now at `CLI\LLMSensitiveDataGoverance.CLI.csproj`; no nonexistent `src` paths are used.
- Fixed `LabelPriority` enum values become configurable integer priorities. The five bundled names are an example policy, not a Microsoft-defined standard.
- Version 1 `protection`/metadata JSON is replaced by the documented version 2 schema. Old/unknown fields fail validation rather than being ignored.
- `ISensitivityLabelService`, mutable repository CRUD/cache classes, `LabelClassificationService`, `GroundingDataProcessor`, `LLMResponseProcessor` and the old formatter/validator surface are replaced by `LabelCatalog`, `ContentDetector`, `GovernancePolicy` and `GovernedGenerationService`.
- Use `AddSensitivityLabelServices(catalog).AddAgentIntegration()` for offline DI. Missing dependencies are no longer discovered only at first classification.
- Classification is a suggestion, not an automatic permission grant. No matches produce Unclassified, not Public. Hardcoded confidence numbers were removed because they were not calibrated probabilities.
- Unknown, inactive, untrusted or missing labels are rejected for generation; exceptions no longer become permissive default labels.
- Source access, provider, purpose and every input are checked before generation; the output is checked afterwards. Denied outputs have no original-content property.
- CLI input must specify exactly one of `--file` and `--content`; inspection does not require `--source`. Broken configure/XML/verbose/output-file options were removed instead of preserving unsupported behavior. Redirect permitted JSON output using the shell when needed.
- Local encryption has a new authenticated `v2` envelope and requires a host-supplied key. There is no automatic conversion from prototype ciphertext or built-in static key.
- Obsolete, non-runnable performance/Docker/Prometheus samples were replaced with runnable examples, synthetic fixtures and offline verification. Production deployment is not claimed.

## Purview compatibility boundary

The former README's "Microsoft-compliant" and copy/paste-protection claims were not supported. This version explicitly separates offline label mapping from actual tenant policy, file labeling, RMS rights and Microsoft 365 Copilot features. Production MIP/Graph integration remains a separate task with authentication, licensing, file-format and deployment requirements.

Existing application integrations must migrate to the new host-verified request model; do not restore an implicit Public/Internal fallback for compatibility.

## Reconciliation with the upstream service-testability refactor

The modernization includes the upstream refactor from PR #1 rather than treating the older local checkout as the final base. Test coverage is migrated into the active .NET 10 solution under lowercase `tests` so Windows and Linux discover the same projects.

| Upstream behavior or API | Disposition |
| --- | --- |
| Exception constructors/formatting and `ValidationResult` errors/warnings | Retained compatibility APIs and migrated upstream tests |
| Injectable analyzer/classification/formatter interfaces | Replaced by `IContentDetector`, `IChatClient` and deterministic policy boundaries; failure, denial and payload tests exercise those seams |
| AES roundtrips for long, Unicode, JSON and special-character content | Ported to host-key AES-GCM tests; wrong-label, wrong-key and corrupted-envelope rejection remain covered |
| Active-label filtering and priority inheritance | Explicit inactive-label denials and highest-priority output-floor tests |
| Restrictive source handling and pattern offsets | Every-source authorization and exact-span/redaction tests |
| Mutable repository CRUD, cache invalidation, existence/count/active queries | Retired as runtime mutation APIs. `LabelCatalog` loads a validated configuration snapshot, exposes defensive copies and rejects unknown/inactive IDs; changes require a newly validated catalog |
| Per-user allow lists and expiration validation | Not silently imported. Version 1 fields are rejected. The trusted host must enforce user/source ACLs, source expiration and retention before constructing a request; local group/purpose/provider/source checks are additional controls, not replacements for those upstream systems |
| Protection-setting merge, visual/clipboard flags and formatter output | Replaced by per-source policy evaluation and label inheritance. No composite metadata object claims OS clipboard or Microsoft file protection |
| Demo key identifiers, algorithm-list helpers and permissive decrypt checks | Retired in favor of a mandatory host-provided AES-GCM key and actual authenticated decryption |

Tests tied exclusively to retired mutable models and APIs are replaced by the corresponding policy/catalog tests rather than left as an orphaned .NET 8 test project. Retained compatibility exceptions are not used to expose raw provider errors through the governed generation path.
