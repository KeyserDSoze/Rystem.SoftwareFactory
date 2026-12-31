# ADR 027: Copilot project team selection

## Decision

Expose the selected project's preset IDs, available presets and resolved
profiles. Propose a replacement selection through a separate project-scoped
record. Apply and undo through the existing revision-checked assignment
service, validating presets again when saving.

## Consequences

The global settings and already started runs remain unchanged. Missing
presets can be read and cleared. An intervening selection edit prevents
applying or undoing an older proposal. Removed presets can also prevent undo.
