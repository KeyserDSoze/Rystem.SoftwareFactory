# Resolve design findings

Open a completed design evaluation in the project team workspace. Select the
reviewer or acceptance findings to address, then choose **Create resolution
proposal**. The project must still be awaiting design approval at the same
revision as the evaluation. A scoped evaluation limits work to that feature.

The new session records the source run, its revision, and the selected findings.
The creator receives this snapshot and the saved design. Feature IDs, order
and hierarchy must remain unchanged. The proposal must change the design.
Independent reviewers and the project manager assess the proposal before it
can be applied. The source evaluation remains unchanged.

The work endpoint accepts `mode: "resolve"`, `sourceRunId`,
`sourceRunRevision` and `findingIndexes` with the project revision, design
kind and matching feature scope. Indexes are zero-based, in reviewer order
followed by acceptance reviewer order. Select 1–100 distinct findings.
Stale revisions, invalid selections, structural changes and unchanged proposals
are rejected. Resolution is currently design-only and is never started
automatically by Autopilot. A proposal does not guarantee every finding is
resolved. Inspect the independent review before applying it.
