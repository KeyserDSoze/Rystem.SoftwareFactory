# Software Factory Constitution

## Principles

### I. Domain-driven design
Model business rules in Domains. Business coordinates use cases through ports. Infrastructure implements ports and Applications exposes entry points.

### II. Test-driven development
Write observable tests first. Record a failing test, implement the behavior, then record passing tests. Keep feature and cross-feature flows traceable.

### III. Specifications
Maintain a spec, plan and tasks for each feature using GitHub Spec Kit. Update ADRs when architectural decisions change.

### IV. Security and evidence
Keep credentials outside source control. Isolate generated code execution. Report the scope and outcome of each check without claiming unverified results.

### V. Reproducible operations
Use Docker Compose for local services and Kubernetes for scaling. Make host ports configurable. Document prerequisites and rollback procedures.

**Version** 1.0.0
**Ratified** 2026-12-27
**Last amended** 2026-12-27
