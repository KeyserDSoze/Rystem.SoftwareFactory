# ADR 008 — Persistent project team runs

## Decision

Use one resumable project team engine for guided and automatic work. Persist candidate versions, independent reviews and project manager decisions. Apply candidates against the project revision through domain transitions. Keep verification on isolated workers.

Store immutable project snapshots before changes and expose revision-checked restoration. Retrieve bounded project context and decision memory for AI tasks. Record provider usage without prompts or credentials.

## Consequences

Project team work requires more model calls. Configure round and call limits before unattended operation. Stored snapshots and usage records need retention controls. Provider token estimates and costs remain approximate.
