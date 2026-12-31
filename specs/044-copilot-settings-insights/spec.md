# Copilot settings and usage insights

Provide read-only, scoped views of safe settings and the retained AI usage ledger.

- Settings and Teams can inspect a curated settings summary without endpoint URLs,
  secret identifiers or credentials. Detailed routes remain in the routing reader.
- The usage reader summarizes retained attempts for the current UTC month or all
  retained history, optionally filtered by task or integration.
- Separate provider-reported token counts from estimates and known cost estimates
  from attempts without a cost. Group by task, model or UTC day with pagination.
- Reject invalid arguments and keep tools subject to normal scope and disabling.
- Expose the readers through read-only MCP. No setting or budget changes occur.
