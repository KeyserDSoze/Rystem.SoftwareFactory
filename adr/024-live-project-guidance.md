# ADR 024: Live guidance at work step boundaries

## Decision

Read the current project guidance before each team step. A running provider
call retains the guidance it received. Record each change of revision with
its text, phase, round and first completed call in the run history.

## Consequences

The next step sees edits without restarting the run. Failed steps do not
record a completed use. Forks start a new history. Existing runs gain history
on their next successful step. Stored guidance may contain sensitive project
information and has the same access requirements as the run.
