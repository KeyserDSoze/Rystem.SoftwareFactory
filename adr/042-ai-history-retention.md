# ADR 042 — Manual AI history retention

## Decision

Provide an administrator-only preview and explicit batch deletion for old,
completed AI usage and request traces. Recheck eligibility and revisions in
the store. Write a metadata-only receipt in the same transaction. Preserve
running requests, their usage and records with unknown completion states.

## Consequences

Deletion can break historical provenance links and reduce the samples used
for token estimation. Operators must retain backups or exports as needed.
There is no scheduled deletion. PostgreSQL scans the AI history kinds to
find candidates, so large installations should measure preview query costs.
