# ADR 031: Filtered annotation batches

## Decision

Add project-scoped tags and status, path and tag filters with pagination.
Capture the exact thread revisions for bulk changes and Copilot proposals.
Update up to 100 existing threads in one atomic document-store operation.
PostgreSQL uses a transaction and consistent lock order. The memory store
checks and writes under one lock.

## Consequences

Any stale revision rejects the entire batch, including undo. Proposals
show every affected thread before approval. A filtered proposal must match
at most 100 threads. Copilot reads eight summaries per page. Tags are
case-insensitive for filtering and retain their display spelling.
