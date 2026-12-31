# Work interruption review

The automated cases use simulated AI providers and an in-memory document store.

- Cancelling an active step from a second workflow instance signals the provider.
- A late response cannot replace a cancelled run.
- Stopping Autopilot preserves the work run and allows resumption.
- Resuming while an uncooperative provider holds the work lease retries later.
- Playwright checks that cancellation remains available during a running step.

The full solution build, .NET tests, frontend build, Vitest and Playwright suite
are checked in CI. Live provider cancellation, billing behavior and
multi-instance PostgreSQL operation still require environment verification.
