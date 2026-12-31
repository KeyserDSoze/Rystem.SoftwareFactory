# PostgreSQL transaction verification

Verify the real PostgreSQL document store rolls back all earlier writes when
a later revision conflicts. Concurrent overlapping batches must have one
winner. Copilot batch approval and undo must preserve thread and proposal
revisions. Isolate test data and require the database in CI.
