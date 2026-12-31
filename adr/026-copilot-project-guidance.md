# ADR 026: Copilot project guidance proposals

## Decision

Expose a project-scoped guidance reader, a proposal tool and an autopilot
plan reader. Store proposed guidance separately from the project. Apply and
undo using the guidance revision. Show the before and after text in Copilot.

## Consequences

Guidance can be changed while work is running. The next work step reads the
saved revision. An intervening edit prevents applying or undoing an older
proposal. Guidance is sent to configured AI providers, so it must exclude
secrets. Other reference page editors still need comparison.
