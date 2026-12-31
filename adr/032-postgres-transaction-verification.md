# ADR 032: Verify document transactions on PostgreSQL

## Decision

Run the document store integration tests against a PostgreSQL 17 service in
a dedicated GitHub Actions job. Each test creates and removes its own schema.
Require the connection in CI so a missing configuration fails the job.

## Consequences

Local tests can opt in with a connection string for a disposable database.
The database user needs permission to create and drop schemas. Tests cover
rollback, competing updates and the Copilot batch approval and undo path.
The job uploads its test results for inspection.
