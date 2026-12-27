# 002 — AI routing

## Decision

Configure integrations and ordered targets per task. A role can override the task's targets. The router calls OpenAI-compatible chat endpoints and tries the next configured target when a call fails.

## Consequences

Secrets are supplied by server configuration. Hosts must be explicitly allowed. The first adapter supports compatible chat completions. Azure OpenAI uses its deployment endpoint and api-key header. Streaming, cost accounting and Microsoft 365 Copilot require additional adapters.
