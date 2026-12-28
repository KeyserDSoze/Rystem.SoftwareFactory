# Plan

Use a self-contained .NET supervisor and per-user startup registration. Keep
Docker Compose as the deployment unit. Package the tracked stack alongside
platform-specific binaries. Run managed verification only in restricted
containers. Provide a static download portal and preserve manual remote API
connections. Validate with xUnit, Playwright and release packaging checks.
