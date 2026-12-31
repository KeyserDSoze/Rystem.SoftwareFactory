# AI trace recovery verification

xUnit covers live, expired, legacy and completed traces, competing recovery
workers, a concurrent renewal and persisted dispatch intent. A PostgreSQL
integration test verifies the running query and revisioned recovery. Playwright
checks the interrupted request details using a simulated API response. Guide
captures show the same state in English and Italian.

Recovery cannot establish whether a provider received or completed a request.
It does not replay requests. Trace persistence is best effort.
