# ADR 029: Project stakeholder personas

## Decision

Store fictional stakeholder personas per project with an independent revision.
Use names, roles, goals and constraints as bounded context in generation and
team work. Read the current revision at each step and record changes in the
run history. Expose read and proposal tools to project-scoped Copilot.

## Consequences

The editor and proposals use optimistic concurrency. Apply and undo require
the expected revision. An in-flight call keeps its original context. Store
role descriptions only, without personal data or secrets. Up to 12 personas
and 6000 text characters are accepted. Existing projects start with no
personas.
