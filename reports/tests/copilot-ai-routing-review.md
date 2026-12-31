# Copilot AI routing review

xUnit covers ordered routes, active role overrides, the Copilot fallback,
pagination, invalid filters, scope, disabled tools and secret exclusion.
The MCP test checks the advertised filters and read-only response. A proposal
test exercises approval and undo without changing integrations.

Playwright covers the tool preference control and captures the guide in both
languages. Tests use simulated settings and AI replies. Live provider behavior
requires configured credentials.
