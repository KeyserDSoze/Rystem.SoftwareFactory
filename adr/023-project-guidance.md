# ADR 023: Standing project guidance

## Decision

Store bounded user-authored guidance per project, with optimistic revisions.
Capture its text and revision when a team work run starts. Pass that snapshot
to each role as project preferences. Forks retain the source snapshot.
Legacy direct generation reads the latest guidance at each step.

## Consequences

Editing or clearing guidance affects new runs. Existing runs retain their
original guidance. Older runs without a snapshot use empty guidance.
Guidance is included in project context sent to configured AI providers.
It does not override system constraints or guarantee model compliance.
Do not store secrets in guidance.

The snapshot behavior is superseded by [ADR 024](024-live-project-guidance.md).
