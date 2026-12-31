# PostgreSQL transaction verification

The PostgreSQL integration tests exercise the production document store using
PostgreSQL 17 in the `postgres-integration` GitHub Actions job. They create
a unique schema per test and drop it after use. The job requires a connection
and uploads the TRX results.

For local verification, use a disposable PostgreSQL database and set
`FACTORY_POSTGRES_TEST_CONNECTION` to an Npgsql connection string. The user
needs permission to create and drop schemas. Then run

```sh
dotnet test tests/backend/Factory.Tests.csproj --filter FullyQualifiedName~PostgresDocumentStoreTests
```

Set `FACTORY_POSTGRES_TEST_REQUIRED=1` to fail when the connection is missing.
Without a connection, ordinary local test runs skip these integration tests.
Keep connection credentials out of source control and logs.

The tests cover transaction rollback across document kinds, overlapping
batches, and Copilot approval and conflict-safe undo. They do not establish
performance under production load.
