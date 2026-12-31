# Autopilot preferences verification

xUnit covers project isolation, validation, revisions, session immutability,
proposal approval, undo and stale edits, and atomic create rollback. The
PostgreSQL CI job covers create-if-absent and rollback in real transactions.
Playwright covers saving and reloading defaults and reviewing Copilot proposals.

Live provider execution is outside these tests.
