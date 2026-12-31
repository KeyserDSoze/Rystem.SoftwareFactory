# Assisted version review

## Scenarios

Compare two project revisions, including the current revision, and inspect
changed files. Ask AI to explain the selected comparison with explicit
instructions. Select an existing test or implementation file to request a
regeneration proposal. Review, apply, reject or undo the proposal.

## Boundaries

Comparison is read-only. Regeneration sends the selected historical and current
file to the configured implementation model. Sensitive paths are excluded.
The user must approve a proposal against the current revision. Active
Autopilot sessions must be stopped. Test changes invalidate red and green
evidence. Implementation changes require red evidence and invalidate green
and review evidence.

## Success criteria

- Two existing revisions produce a deterministic file summary.
- AI explanation does not change the project.
- A generated file is never applied without approval.
- Stale revisions, unsafe paths and invalid model output are rejected.
