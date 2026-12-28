# ADR 017: Stable squad checkpoint identity

## Decision
Identify a completed squad request by a versioned hash of project, revision,
task, role, round, prompt and input. Routing and model limits do not change
this identity. Retain the original configuration-dependent key as a
compatibility lookup and link matching old entries through aliases.

## Consequences
Changing a model alone reuses completed responses in the same revision.
Change the input, instruction or project revision to generate a new response.
Old checkpoints can be linked only when their original configuration is
available. Aliases do not add history entries or budget counts. Checkpoints
contain generated output and require project-level access and retention controls.
Concurrent requests may still issue duplicate provider calls before a
checkpoint is saved.
