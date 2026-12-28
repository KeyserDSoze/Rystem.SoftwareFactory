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

A preset can define a separate acceptance team with its own reviewers, project
manager, score thresholds and round limit. After creation approval, acceptance
reviews the candidate and can return it for revision. Either round limit can
end the run. The resolved acceptance team is frozen when the run starts.

Optional budgets limit logical AI calls, elapsed minutes and estimated USD
cost. Time is checked before each step. Cost budgets require explicit input and
output token caps and prices for each provider target. Each retry or fallback
reserves its maximum configured cost. Unknown outcomes retain the reservation.
Actual costs rely on provider reports and configured prices. View reservations
in the work session. Budgeted runs use local context without embedding calls.
