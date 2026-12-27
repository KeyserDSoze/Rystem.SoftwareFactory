# 003 — Verification and isolation

## Decision

Require design and scaffold approval, then failing tests before implementation and passing tests before review. A dedicated worker claims leased jobs and runs generated code in a resource-limited container without network access.

## Consequences

The worker image preloads the supported dependencies. New dependencies need an audited image update. Native platforms require separate host-specific runners. The worker and its Docker daemon are trusted infrastructure.
