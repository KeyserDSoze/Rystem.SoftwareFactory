# 001 — DDD and shared workflow

## Decision

Use .NET 11 with Domains, Business, Infrastructures and Applications projects. React and TypeScript provide the workspace. PostgreSQL stores versioned documents using optimistic concurrency.

## Consequences

The domain owns approval and test gates. Business coordinates AI and persistence through ports. Generated artifacts remain in the project until exported. A separate worker executes verification jobs in isolated containers.
