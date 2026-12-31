# ADR 025: Cooperative interruption of project work

## Decision

Cancel runnable work with a revision-checked state update. Watch stored state
while a step runs and pass a linked cancellation token to the provider.
Autopilot watches its lease and status in the same way. Stopping the pilot
preserves the work run for resumption. Verify ownership again before saving a
pilot step. A conflicting work lease is retried on a later tick.

## Consequences

The mechanism works across API instances sharing the document store. Cancellation
is cooperative and cannot reverse completed external effects. Providers that
ignore cancellation may continue until their request times out. A response
that arrives after cancellation cannot replace the cancelled run.
