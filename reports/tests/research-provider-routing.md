# Research provider routing verification

xUnit uses simulated HTTP handlers to test provider order, authorization,
fallback, cancellation, empty results, invalid responses and URL filtering.
Playwright checks the displayed provider order, explicit search and source
attribution. Live provider keys and charges are excluded from these tests.
