# Copilot AI routing reader

## User scenarios

### Inspect a route

From Settings or Teams, ask Copilot to explain the configured target order.
The reader returns the task routes, effective Copilot fallback and active
role overrides with model capabilities.

### Review a change

Ask Copilot to propose a route using an existing integration. The user reviews
and approves the proposal. Undo remains revision checked.

## Requirements

- Restrict the reader to Settings and Teams in Copilot.
- Allow task and integration filters and pagination for integrations and roles.
- Exclude endpoints, credentials and secret identifiers.
- Respect disabled tools and expose the same read-only operation to MCP.

## Acceptance

Tests cover safe metadata, ordering, pagination, invalid filters, scope,
disabled tools, MCP and proposal approval and undo.
