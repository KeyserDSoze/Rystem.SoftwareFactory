# Plan

Wrap chat routing in a request-scoped recorder using the document store.
Record each chat attempt. Streaming fallback is covered by spec 031. Extend
usage and successful provenance with optional identifiers for older records.
Add read-only API endpoints and a Settings view. Verify with simulated HTTP
providers, concurrent requests, streaming tests and Playwright.
