# ADR 028: Copilot global preset catalog

## Decision

Expose a settings-scoped catalog reader and a proposal tool for preset
upserts, explicit removals and default changes. Validate the complete
settings with the existing preset rules. Reuse the settings proposal approval
and undo path. Preview only changed settings sections.

## Consequences

Upserts replace the complete preset. A null default clears that activity's
global selection. Invalid inheritance or defaults reject the proposal.
Removing a preset may leave project selections referencing it. Existing runs
retain their original lineup. Concurrent settings edits invalidate proposals.
