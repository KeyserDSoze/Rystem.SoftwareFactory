# ADR 036: Read routing context in Copilot

## Decision

Expose a read-only AI routing tool on Settings and Teams. Return configured
and effective routes, active role overrides and paged integration metadata.
Exclude endpoint URLs and secret identifiers. Keep route changes in the
existing revision-checked proposal workflow.

## Consequences

The tool is subject to existing tool preferences and page scope. Read-only MCP
clients can use the same filters. Copilot's empty route resolves to analysis.
