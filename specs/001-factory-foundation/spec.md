# Feature Specification — Software Factory foundation

## User scenarios

### P1 — Design a project
A user creates a project with a brief and selected platforms. The autopilot produces a feature hierarchy with acceptance criteria and test flows. The user can edit and approve the design.

### P2 — Scaffold and verify
After approval, the factory generates DDD project structure and specifications. The user approves the scaffold, generates tests and queues verification. A failing test run permits implementation. A passing run permits review.

### P3 — Configure a team
The user configures model integrations, ordered task routes and role overrides. Settings can be exported to or imported from GitHub, Google Drive and OneDrive.

## Acceptance criteria

- Invalid stage transitions and unsafe artifact paths are rejected.
- Concurrent writes cannot silently overwrite a newer revision.
- Verification jobs are leased to a separate authenticated worker.
- A project archive includes generated files and test evidence.
- The web workspace supports English and Italian navigation.

## Scope

The initial isolated runner supports .NET and React. Native toolchains need dedicated runners.
