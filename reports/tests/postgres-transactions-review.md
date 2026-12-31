# PostgreSQL transaction verification

The dedicated CI job runs `PostgresDocumentStoreTests` against PostgreSQL 17.
It requires a connection, creates isolated schemas and uploads TRX results.
The tests exercise rollback across document kinds, concurrent overlapping
updates, and Copilot batch approval with conflict-safe undo.

Local runs without a PostgreSQL connection skip these tests. The CI job is
the evidence for a real database run. Production load and failover remain
outside the scope of this suite.
