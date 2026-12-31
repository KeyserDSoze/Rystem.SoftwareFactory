# Copilot squad streaming

## Goal
Allow a configured Copilot squad to prepare a response before its final role
streams the user-facing answer and uses the existing scoped tools.

## Acceptance
- Execute roles in configured order for each round, using each role's targets.
- Stream only the final role. Keep earlier drafts out of the conversation.
- Require native streaming support on at least one final-role target. See spec 031 for fallback before output.
- Keep proposals subject to explicit approval and save only completed turns.
- Preserve single-role and unconfigured squad behavior.
