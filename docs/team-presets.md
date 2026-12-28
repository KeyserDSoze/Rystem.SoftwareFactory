# Reusable project team presets

In AI teams, create a named preset for design, scaffold, tests, code or review.
Choose the lead contributor, reviewers and project manager. A preset can also
set rounds, score thresholds, consultants and research limits. Create a
variation to inherit its parent's values. Enable only the fields to override.
Arrays and criterion maps replace the inherited value in full. An empty array
or map clears it. The reviewer average can be explicitly cleared.

Set a default preset per activity in settings. In the project workspace, choose
**Project team presets** to override the global default for that project. An
unselected activity uses the global default, then the existing direct team
profile, then the built-in lineup. The plan shows the resolved lineup.
The project manager decides whether the candidate can proceed.

Preset IDs are unique. A parent must belong to the same activity. Cycles,
chains longer than 12 presets, invalid roles and invalid thresholds are
rejected. A project selection is revision checked. Runs retain the resolved
lineup from their start, including when a preset later changes. If a selected
preset is removed, update the project selection before starting new work.

The current model has one iterative team per activity. Separate create and
acceptance teams, and per-activity budget controls, remain future parity work.
