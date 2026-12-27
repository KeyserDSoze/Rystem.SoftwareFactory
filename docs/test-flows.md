# Test flows

A feature contains acceptance criteria and one or more flows. Each flow lists feature IDs, steps and the expected result. A flow can reference multiple features to describe an end-to-end combination.

The scaffold writes these descriptions to docs/test-flows.md and the acceptance criteria to each feature specification. Tests generated under tests/ should reference the flow IDs. The worker records executed and failed test counts, along with a summary, against the project revision.

## Factory verification

| Flow | Evidence |
| --- | --- |
| Approve design before scaffolding | tests/backend/SoftwareProjectTests.cs |
| Require red before implementation | tests/backend/SoftwareProjectTests.cs |
| Reject unsafe archive paths | tests/backend/SoftwareProjectTests.cs |
| Open workspace and settings | tests/frontend/shell.spec.ts |
| Capture guide screens | tests/frontend/workspace.guide.ts |

The browser smoke test uses the unauthenticated UI. It does not verify AI providers, PostgreSQL or deployment.
