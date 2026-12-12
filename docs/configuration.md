# Configuration and privacy boundaries

`config\labels.json` is the version 2 label schema. The CLI copies it beside the executable and resolves its default independently of the working directory. Supply `--config <path>` before the subcommand to override it.

## Label configuration

The root object has `version`, `personalDataLabelId`, `restrictedDataLabelId`, `labels`, and `externalMappings`. Unknown fields, malformed JSON, duplicate IDs/priorities, inactive detection targets and invalid external mappings fail validation. Configuration errors are not repaired by silently inventing a default label.

Each label has:

| Field | Meaning |
| --- | --- |
| `id`, `name` | Local policy identity and display name |
| `priority` | Unique, nonnegative integer; larger values win inheritance |
| `isActive` | Defaults to true; inactive labels cannot authorize content |
| `preventGrounding` | Rejects use, including generated output with this label |
| `requireFileProtection` | Rejects because no file-protection provider exists |
| `allowedGroups` | Caller must belong to at least one configured group |
| `allowedPurposes` | Exact allowed purpose strings |
| `allowedProviders` | Exact allowed providers (`mock` or `azure` in the generation service) |
| `allowedSources` | Exact trusted source identifiers |

Empty constraint lists add no constraint; they do not override restrictions from other labels. Each source and each detected label is checked separately. For `allowedSources`, `prompt` and `output` are reserved processing-stage identifiers; include them when a label should authorize those stages as well as a document source.

Personal detection mappings must reference an active label below the active restricted label. The restricted label must block grounding. The bundled policy maps email/phone to Confidential and payment cards/SSNs to Restricted. Even a trusted Public label cannot override detected restricted data. Detected personal data is redacted only after the caller is authorized for its effective label.

This reference implementation conservatively rejects a request containing any denied source. It does not silently drop sources, automatically downgrade after redaction, or treat an absence of matches as Public.

## Offline Purview mapping

An external mapping explicitly connects `tenantId`, `labelId`, and `scope` to `localLabelId`. The sample GUIDs are invented fixtures. Only the `file` scope is currently supported. GUID matching is case-insensitive through normalization.

`IExternalLabelResolver.Resolve(tenantId, labelId, scope, isTrusted)` rejects untrusted or unmapped identities. Its result is only a local policy ID. The host must independently verify provenance, source ACLs and actual Microsoft usage rights. The resolver does not fetch tenant policy, verify a token, open a protected file, or apply a label. Container labels must not be presented as item labels.

For future integration, Graph `assignSensitivityLabel` is asynchronous, has protected/metered prerequisites and cloud/file limitations, and requires justification for lowering/removing a label. A successful request submission is not proof of completed protection.

## Limits and failure handling

- Maximum individual inspected text: 32,000 UTF-16 code units; regex timeout: 200 ms per pattern.
- Maximum generation request: eight documents and 64,000 total prompt/document code units.
- CLI request/evaluation files: at most 1,000,000 bytes.
- Provider deadline: 30 seconds; generated output is buffered and inspected before release.
- Denied results contain no content. Audit events contain only correlation ID, policy version, stage, action, reason, label ID and finding types.
- Audit is in memory and included as content-free JSON metadata, not automatically persisted. A production audit sink must define retention, access and deletion rules; do not attach raw texts to events.

These are reference implementation defaults, not legal retention requirements or a comprehensive privacy program.

## Local encryption

`EncryptionService` requires a host-supplied 32-byte key. It uses AES-GCM with a fresh 12-byte nonce, a 16-byte authentication tag, and the label ID as associated data. Wrong keys, changed labels and tampering fail decryption. There is no built-in key, key store, old-envelope migration, file-rights management or automatic encryption of generation results.

`requireFileProtection` is deliberately not satisfied by this byte-encryption utility: Microsoft Information Protection requires a separate production integration.
