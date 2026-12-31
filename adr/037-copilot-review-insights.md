# ADR 037: Expose review criteria and project manager decisions

## Decision

Read the effective project review policy through the same preset resolution
used when a work run starts. Expose saved manager verdicts, actions and reviewer
scores for the selected project and round. Page activities and criteria to
keep tool results within the response budget.

Copilot may propose a decision memory note. The note enters project context
only after explicit approval. Rejection and undo change the proposal state.
The note never changes a work run's verdict or its acceptance gates.

## Consequences

The proposal is a single revisioned document. Undo removes its contribution
to future context while preserving the proposal history. Work already in
progress may have read the earlier note. Existing manual notes remain readable.
