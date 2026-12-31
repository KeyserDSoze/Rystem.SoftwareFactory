# Annotation batch review

The project review browser filters by artifact, status and tag. It supports
selection across pages and at most 100 updates per batch. Copilot presents
each affected thread before approval. Thread revisions are checked on apply
and undo. Tags retain their display spelling and match without case.

xUnit covers filtering, isolation, duplicate IDs, stale revisions, atomic
memory-store writes, tag changes and Copilot undo conflicts. Playwright
covers filtering and bulk selection and update against a simulated API.

Batch approval updates the proposal and threads in the same transaction.
The PostgreSQL implementation uses ordered updates.
A live PostgreSQL rollback and load test remain to be run on provisioned
infrastructure. Guide images use simulated data.
