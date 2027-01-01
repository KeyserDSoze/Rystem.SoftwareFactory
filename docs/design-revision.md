# Refine or rewrite a design

In the project team workspace, select a feature scope or the whole project,
then open **Refine or rewrite design**. Choose a mode and describe the objective.
The objective is saved with the session and supplied to the creator,
reviewers and project manager.

Refinement asks for the smallest useful changes. Feature IDs, order and
hierarchy must remain unchanged. The size of text changes is assessed by
reviewers. Rewrite allows new features and reorganization while retaining every
existing feature ID as a stable reference. Both modes require a changed design,
valid flows and dependencies, and preserve features outside the selected scope.

Review and explicitly apply the proposal. Generation, forks and application
validate the design against the saved revision. Concurrent project changes
invalidate the session. The API accepts `mode: "refine"` or `mode: "rewrite"`
with a nonempty `objective` of at most 4,000 characters, for design in
`DesignReady`. Autopilot does not start these modes automatically.
