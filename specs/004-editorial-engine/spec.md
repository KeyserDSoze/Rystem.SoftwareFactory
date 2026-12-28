# Project team execution and project history

## Stories

- An operator configures creators, reviewers and project managers for each stage.
- A project owner reviews a candidate and its findings before applying it.
- Autopilot advances through project team rounds and verified red and green gates.
- An operator searches project context, records decisions and compares revisions.
- An operator inspects provider usage and configures model limits.

## Acceptance criteria

- Invalid candidates and incomplete project manager decisions cannot be applied.
- A major accepted finding requires revision.
- Interrupted work resumes from its last saved step.
- Concurrent project edits invalidate stale candidates and restores.
- Restoring a snapshot preserves the state being replaced.
- Context search remains project-scoped and bounded.
- Usage records exclude prompts and credentials.
