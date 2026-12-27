# Contextual Copilot, squads and Pages

## User stories

- An administrator asks Copilot about the active workspace and receives answers based on permitted tools.
- An administrator previews, applies, rejects or undoes a proposal without overwriting concurrent edits.
- An administrator configures role order, model targets and rounds per task.
- An operator previews the Autopilot plan, sets limits and pauses at approval gates.
- An operator publishes the static frontend to Pages and connects it to a separately hosted API.

## Acceptance criteria

- Tools are scoped, can be disabled and cannot execute commands.
- Project changes respect domain stage and path rules.
- Completed squad calls are checkpointed; the plan and history are visible.
- Autopilot respects approval gates and the completed-call budget.
- Pages builds with the repository base path and deploys only when enabled.
- Remote API requests require HTTPS and explicit CORS configuration.
