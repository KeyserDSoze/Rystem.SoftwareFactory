# Checkpoint and parity review

## Finding

The original squad checkpoint hash included the complete routed settings.
Changing a model or its limits could repeat a completed request. GhostWriter's
[checkpoint design](https://github.com/KeyserDSoze/GhostWriterFramework/blob/b05d1356913ac2e94ec1248f3cc9df881c716ef9/docs/checkpoints.md)
uses logical request identity independently of routing.

## Resolution

The versioned Factory key includes project revision, task, role, round, prompt
and input. Routes and limits are excluded. A matching legacy entry is linked
through an alias after lookup with the original settings. History and call
counts retain the original entry. New revisions intentionally generate new work.

## Evidence and limits

The checkpoint tests cover route changes, changed inputs and instructions,
project and revision isolation, and legacy lookup. The parity matrix now
separates implemented behaviors from remaining differences and links tests.
The comparison is scoped to the listed areas. It does not establish full
reference equivalence. Concurrent calls may both reach a provider before
a checkpoint is saved. Legacy entries cannot be found after a route change
unless the original configuration was first used to create an alias.
