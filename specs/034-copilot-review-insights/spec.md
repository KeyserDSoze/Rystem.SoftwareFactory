# Copilot review insights

## User scenarios

### Inspect criteria and decisions

In a project, ask Copilot for the effective review criteria for an activity.
Inspect reviewer thresholds, the project manager and independent acceptance.
Ask for saved manager verdicts and select a run and round to inspect actions
and reviewer scores.

### Record a project decision

Ask Copilot to propose a decision memory note. Review the topic, state and
reason. Apply, reject or undo the note. Only an applied note enters future
project context.

### Edge cases

Reject invalid activities, foreign run IDs and invalid offsets. Keep work
verdicts unchanged. Older runs can lack independent acceptance.

## Requirements

- Resolve criteria using the same project selection and presets as work runs.
- Restrict readers and proposals to the selected project.
- Exclude candidate content and role instructions from decision summaries.
- Page policies, decisions, actions and reviewer scores.
- Keep proposal transitions revision checked and auditable.

## Success criteria

- A selected preset's thresholds and acceptance appear in the reader.
- A manager decision can be inspected without exposing the candidate.
- A proposed note is absent before approval and after undo.
