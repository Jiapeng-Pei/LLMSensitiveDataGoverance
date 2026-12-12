# Agent integration library

The library provides `GovernedGenerationService`, a deterministic `IChatClient` mock, and dependency-injection registration.

Both prompt and documents are checked before generation. Output is buffered, checked, and labeled at least as restrictively as permitted inputs. Denied data never reaches the provider. Audit records omit content.

See the [integration guide](../docs/agent-integration.md), [API reference](../docs/api-reference.md), and runnable `examples\AgentIntegration` project. CLI trust flags are demo assertions, not authentication.
