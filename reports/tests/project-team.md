# Project team verification

The project team checks cover role catalog uniqueness, legacy data reads,
decision workflows, design fork conflicts, revision checks, order-only merges
and invalid cross-feature references. Browser tests cover role selection and
explicit conflict resolution.

The design merge treats each top-level feature and its children as a unit.
Platform changes remain manual. CI records the results for each commit.
