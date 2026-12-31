# Project autopilot preferences

A project owner can save defaults for future autopilot sessions and review
Copilot proposals before changing them.

## Acceptance

- Store repair and AI call limits, design and scaffold approval, team application
  and user choice mode per project with revision checks.
- Validate limits and choice mode. New sessions can use saved defaults.
- Changing defaults never changes a running session.
- Copilot can read defaults and propose a complete replacement. Apply, reject
  and undo require explicit decisions. Stale proposals cannot overwrite edits.
- Commit a proposal decision and its preference change atomically, including
  the first creation of a preference record.
