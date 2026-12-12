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
