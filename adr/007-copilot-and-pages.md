# ADR 007 — Contextual Copilot and static hosting

## Decision

Use an allowlisted, page-scoped tool catalog for Copilot. Persist conversations and proposals in the document store. Apply changes only after an administrator approves a proposal against its original revision. Keep generated code execution on the verification worker.

Configure ordered role squads per task, checkpoint completed responses and expose the plan and approval gates in the workspace.

Build the React frontend for GitHub Pages using a configurable base path. Host the API separately and allow its browser origin explicitly. Require HTTPS for remote API connections and bind the browser token to the selected API URL.

## Consequences

Pages cannot run the API or workers. Deployment requires repository Pages configuration and an available API. Model calls may send selected project content to the configured provider. Checkpoints store model responses and require the same retention controls as project data.
