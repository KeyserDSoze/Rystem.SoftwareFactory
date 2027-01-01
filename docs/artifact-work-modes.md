# Work on saved scaffold, test and code files

Open the project team workspace while the matching deliverable awaits
verification. Expand **Work on selected files**, filter the file list and select
1–12 existing files. The selected content must fit the 200,000-character input
limit. Scaffold work is available in ScriptReady, tests in TestsReady and
implementation in CodeReady. The file groups are based on their paths.

- Evaluate reviews the selection and records findings without changing files.
- Complete appends content and preserves every existing character.
- Refine requests minimal changes for the supplied objective.
- Rewrite requests replacement content for the supplied objective.
- Resolve uses selected findings from a completed evaluation of the same
  deliverable and project revision. A scoped evaluation can only resolve files
  it covered.

The team reviews each proposal and the project manager decides. The user must
explicitly apply the proposal. The API checks exact selected paths, rejects
sensitive filenames and empty or unchanged results, and retains existing
[flow:ID] markers in tests. Concurrent project edits invalidate the session.
The normal stage and test gates remain in force.

These modes edit existing files only. They do not execute generated code, prove
that a refinement is minimal or certify the correctness of a model's changes.
Run the appropriate verification after applying changes. A full reference
comparison and live provider verification remain open.

POST /api/projects/{id}/work accepts `mode`, `artifactPaths` and, for refine or
rewrite, `objective` (up to 4,000 characters). Resolution also requires
`sourceRunId`, `sourceRunRevision` and `findingIndexes`. Selected-file modes
are started manually. Evaluation may also cover the whole deliverable subject
to the existing snapshot size limit.
