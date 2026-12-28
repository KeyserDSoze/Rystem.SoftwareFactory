# Stable checkpoint identity

## Goal
Reuse completed squad responses after AI routing changes while keeping project
revisions, prompts, role order and rounds isolated.

## Acceptance
- Identical requests in the same project revision reuse completed output.
- Changed input, instruction, role, round or revision produces a distinct key.
- Existing checkpoints can be linked when the original configuration is available.
- Linking old entries does not duplicate history or budget counts.
- Interactive Copilot turns remain outside project checkpoints.
