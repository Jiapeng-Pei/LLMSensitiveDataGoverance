# CLI reference

Run `dotnet run --project CLI -c Release -- <command>` from the repository root. Add `--no-build` after building.

All data-bearing output is JSON. Logs/errors do not include raw exception messages, input text or file paths. The CLI does not authenticate request-file identities; it is a local reference/demo tool, not a multi-user authorization gateway.

| Command | Behavior |
| --- | --- |
| `--help` | Display commands/options |
| `validate` | Validate configured labels, detection mappings and external mappings |
| `list-labels` | Show local label definitions |
| `classify --content <text>` | Inspect direct text; emit a suggestion only |
| `classify --file <path>` | Inspect text file; mutually exclusive with `--content` |
| `demo` | Execute four synthetic offline scenarios and assert their outcomes |
| `evaluate [--dataset <path>]` | Compute fixed-fixture rule precision/recall |
| `generate --request <path> [--provider mock\|azure]` | Govern a host-authored request; mock is the default, Azure is explicit opt-in |

The global `--config <path>` option appears before the subcommand. `classify --source <text>` is accepted for migration compatibility but does not confer trust and is not echoed.

Exit codes: 0 for successful inspection/generation/expected demo behavior, 1 for handled input/configuration failures, 2 for a denied `generate` request. The command parser also returns nonzero for invalid syntax.

`demo` includes an expected denial and still exits 0 when all expected outcomes match. `generate` rejects the same restricted material with exit code 2.

## Host-authored generation request

See `examples\Requests\public.json` and `restricted.json`. Both the prompt and each source need a known label and explicit trusted provenance; an unlabeled prompt is not automatically public. `sources` may be empty; prompt and generated output are still checked.

Do not supply arbitrary user-authored JSON to a production service as an authenticated context. The production host must verify identity, groups, source access, label provenance and permitted purpose independently.

## Evaluation

The synthetic dataset records a unique `id`, `content`, and `expectedTypes` array per sample. Metrics use finding-type presence per sample, not the number of repeated matches. Unsupported patterns are not measured. An empty dataset is an error; zero-denominator metrics are reported as 0.
