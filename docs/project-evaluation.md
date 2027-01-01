# Evaluate existing work

Open the project team workspace and expand **Evaluate existing work**. Select
a saved deliverable and start an evaluation. For a design, the current feature
scope can be selected. Scaffold, tests and code can be evaluated as a whole or by selected files.

The configured reviewers and project manager inspect the saved snapshot.
Independent acceptance reviewers also run when configured. The session ends
as **evaluated** even when the verdict requests revision. Inspect the findings
and decision in the session. Evaluation does not create, apply or fork a
candidate. Start a normal work session to make changes.

The project revision is checked before and after each step. An intervening edit
requires a new evaluation. Snapshots over 250,000 characters are refused.
Existing team budgets and provider routing apply. Evaluation cannot request
external research or user choices and is never started by Autopilot.

The API accepts `mode: "evaluate"` in POST `/api/projects/{id}/work`. Omitting
mode retains normal creation. The evaluation uses `choiceMode: "off"`.

## Reference mode comparison

| Reference mode | Factory behavior |
| --- | --- |
| Create | Normal project team work creates and reviews a candidate. |
| Evaluate | Evaluation reviews a saved snapshot and ends without applying it. |
| Review | The project review stage produces a review deliverable. This does not yet cover every reference review mode. |
| Complete | [Design completion](design-completion.md) adds missing features and subfeatures while preserving existing fields. [Field completion](design-field-completion.md) appends criteria, flows and dependencies. [Selected-file work](artifact-work-modes.md) appends to saved files. |
| Refine | [Design refinement](design-revision.md) preserves feature structure and requests minimal changes. Selected scaffold, test and code files can also be refined. |
| Rewrite | [Design rewrite](design-revision.md) can reorganize and add features while retaining existing IDs. Selected scaffold, test and code files can also be rewritten. |
| Compare | Revision comparison is available through Version review. |
| Resolve | [Design resolution](design-resolution.md) creates a reviewed proposal from selected findings. Selected scaffold, test and code files can also be resolved from matching evaluations. |

The reference is the pinned [engine documentation](https://github.com/KeyserDSoze/GhostWriterFramework/blob/b05d1356913ac2e94ec1248f3cc9df881c716ef9/docs/editorial-engine.md).

For selected findings on a current design evaluation, see [design resolution](design-resolution.md).
