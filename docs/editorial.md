# Editorial engine

Software Factory uses a persistent editorial run for design, scaffold, tests, code and final review. The guided workspace and the optional editorial Autopilot use the same engine. The red and green verification gates remain mandatory for the generated code workflow.

## Execution

1. A new design starts with the configured brainstorming roles and rounds.
2. The creator produces a candidate. The domain validates the candidate before review.
3. Each reviewer independently examines the candidate and returns findings with evidence and recommendations.
4. The director addresses every finding, scores the candidate and approves or requests revision. Accepted major or critical findings prevent approval.
5. The next round receives the prior candidate and decision. The configured round limit ends the run when no candidate passes.
6. A passing candidate waits for explicit application. Autopilot may apply it automatically when that option is enabled.

A run saves each completed step, its candidate versions, findings and decisions. An interrupted step can be retried. Leases and revision checks prevent simultaneous writes to the same run. Project changes invalidate older pending runs. A feature-scoped run can refine an existing design feature or produce scoped tests and code. The scope is included in the prompt, and file path and stage validation still apply.

## Configuration

AI teams and Settings contain editorial profiles for design, scaffold, tests, code and review. Select creator, reviewers and director from the configured roles, set the round limit and minimum score, then save settings. Each role uses its configured AI targets. Unconfigured profiles use the default task roles and a technical director. The plan in the project workspace shows the lineup and maximum logical model calls.

Autopilot can pause at design and scaffold gates and can require approval of every editorial candidate. Its call limit counts completed logical steps and checkpoints. Provider fallback attempts and failed requests may incur additional costs. Review the AI usage panel for recorded attempts.

## Context and memory

Project context ranks artifact paths and content against the query, includes a bounded selection of decisions, and reports an approximate token count. Search returns matching file paths and short snippets. The estimate uses a character heuristic and does not guarantee a provider's token count.

The decision memory includes director triage and manually recorded decisions with reasons. Later runs retrieve relevant notes. Context and Copilot tool results are treated as untrusted input. Generated code is executed only by a verification worker.

## Versions

Every project change saves the preceding revision. The workspace compares feature designs or individual files with a saved snapshot. Candidate versions can also be forked and edited as JSON. Each fork receives a fresh review before application. Restoring requires the current revision and a stopped Autopilot. The current state is saved before restoration. Snapshots and editorial versions can contain sensitive project content, so apply the same access and retention controls as for projects.

## Limits

These mechanisms adapt the GhostWriter editorial concepts to software development. They do not import the GhostWriter runtime, UI or literary domain. Reviewers assess the context supplied to them and cannot guarantee exhaustive source coverage. Real provider behavior and generated applications require verification in their configured environments.
