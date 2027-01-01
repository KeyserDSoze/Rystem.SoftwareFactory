# Selected-file work verification

Backend xUnit tests exercise all three deliverables with completion, refinement
and rewrite, scoped evaluation and finding resolution, revision conflicts,
path and size boundaries, fork validation, sensitive filenames and flow marker
preservation. The AI router is simulated.

Playwright tests cover selecting files, submitting objectives and resolving
findings in the workspace. Separate guide captures show the English and Italian
controls using a simulated API. Full regression and deployment results are
available in the repository's CI and Pages workflows.

The tests do not establish the quality of live model output or certify
reference parity. Generated changes still require the normal verification
workflow on a configured worker.
