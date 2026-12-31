# Copilot version review

## User story

As a project owner, I can ask Copilot to compare two saved project revisions,
inspect a changed file and request a reviewed regeneration using an earlier
revision.

## Acceptance

- Compare any two revisions of the selected project, defaulting to current.
- Page changed paths or UTF-16 file excerpts with explicit continuation offsets.
- Reject invalid arguments, sensitive paths and files over the comparison limit.
- Regenerate one existing source or test file using the implementation route.
- Require a current revision, compatible verification stage and stopped Autopilot.
- Save a proposal for human approval. Applying and undoing use existing revision checks.
- Expose only the read-only reader through MCP.
