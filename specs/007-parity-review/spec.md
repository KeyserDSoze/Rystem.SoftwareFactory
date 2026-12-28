# Contextual tools, review votes and project merges

Users can inspect page-specific Copilot suggestions, use optional provider
function calls and approve proposed feature or routing changes. Project team
reviewers can score configured criteria and vote on candidates. Project owners
can fork a scaffolded revision and merge files using a three-way preview.

## Acceptance criteria

- Disabled tools cannot execute, and write proposals require approval.
- Review approval obeys configured criterion and reviewer thresholds.
- Independent file changes merge, overlapping changes require explicit resolution.
- Stale revisions and merges that bypass failing-test verification are rejected.
