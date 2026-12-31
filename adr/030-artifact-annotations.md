# ADR 030: Artifact review threads

## Decision

Store review threads separately from project artifacts. Anchor each thread to
a validated path, UTF-16 offset, exact quote and SHA-256 of the full content.
Mark a thread outdated when the artifact content changes or disappears.
Use revision checks for replies, resolution and withdrawal.

Expose bounded open threads to AI work and read-only Copilot context.
Copilot can propose a comment on an exact range or a status change for one
thread. Comment creation requires the original project revision. Status changes
and undo require the expected thread revision. Undo withdraws a new thread
only if it is unchanged.

## Consequences

Comments survive artifact edits without silently relocating to another
passage. A changed artifact requires a new comment for a current anchor.
Resolved threads remain visible to users and Copilot on request. The next
work step receives up to eight open threads, with bounded message excerpts.
Comments are sent to configured AI providers and must exclude secrets.
