# Project autopilot defaults

In a project, set the repair and AI call limits, approval switches, team
application and user choice mode in Workflow. Select **Save autopilot defaults**
to persist them for that project. **Reload defaults** discards the local draft
after confirmation. Starting autopilot uses the displayed values, including
unsaved changes. A running session retains its original options.

Copilot can read the saved defaults and propose a complete replacement. Expand
the preview and apply or reject it explicitly. An applied proposal can be
undone while the preferences remain at the applied revision. After a Copilot
change, reload defaults to see them. A concurrent edit causes a conflict.

The API exposes GET and PUT on `/api/projects/{id}/autopilot/preferences`.
PUT takes a value and revision. POST to
`/api/projects/{id}/autopilot/start-saved` starts with saved defaults and the
team workflow enabled. The existing explicit start endpoint remains available.
A session copies its options at start. The call limit counts logical completed
steps, and provider attempts may incur additional charges.
