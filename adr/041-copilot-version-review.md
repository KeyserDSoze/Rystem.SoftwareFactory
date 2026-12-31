# ADR 041 — Version review through Copilot

## Decision

Expose a paged, project-scoped version reader through Copilot and read-only
MCP. Add a Copilot-only regeneration proposal that uses the existing version
review service and implementation route. Require an explicit revision and
instructions. Human approval uses the existing revision-checked proposal flow.

## Consequences

The reader limits file excerpts and rejects sensitive paths. Regeneration can
incur provider costs and remains subject to verification gates and Autopilot
state. MCP cannot request regeneration or apply proposals. File contents still
require human review for secrets and correctness.
