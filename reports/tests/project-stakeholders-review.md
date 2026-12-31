# Project stakeholder verification

The xUnit tests cover project isolation, invalid and duplicate IDs, revision
conflicts, live context updates, history and Copilot approval with stale undo
rejection. The Playwright test exercises editing, saving, reloading and proposal
approval and undo against a simulated API. Guide captures use simulated data.

The review checks that persona text is bounded and scoped to the selected
project, and that changes are only applied with an expected revision. Live
model behavior is not established by these tests. Use fictional roles and
avoid personal information or secrets.
