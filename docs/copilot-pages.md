# Copilot page comparison

The reference is [GhostWriter's page registry](https://github.com/KeyserDSoze/GhostWriterFramework/blob/b05d1356913ac2e94ec1248f3cc9df881c716ef9/src/narrarium-site/src/assistant/pages/registry.ts).
Factory adapts the book workflow to software. A mapping below identifies the
closest current context. It does not certify equivalent state readers or
editing tools for each reference page.

| Reference page | Factory context | Remaining difference |
| --- | --- | --- |
| readers | Project team | Project stakeholder personas, goals and constraints |
| ghostwriters | Teams | Role instructions and model targets |
| director | Project team | Project manager decisions and acceptance reader |
| evaluation-style | Teams / project team | Effective review criteria reader and preset proposals |
| autopilot-settings | Project | Session limits and options |
| canon | Project | Domain features and artifacts |
| chapter | Project | Feature work and artifact proposals |
| environments | Project | Design, scaffold and work runs |
| assets | Project | File search and read |
| provocateurs, guardians | Teams | Role configuration |
| squads | Teams | Task squad configuration |
| brainstormer | Project team | Brainstorm roles and runs |
| researchers | Project | Research notes and sources |
| auditors, audit | Quality | Verification results |
| autopilot | Project | Autopilot status, plan and saved defaults |
| research | Project | Research notes |
| app-state | Settings | Safe settings and usage readers, routing reader and proposals available. Other settings editors remain open |
| team-hub | Teams | Role and squad plans and routing reader |
| annotations | Project artifacts | Filtered and bulk status proposals with revision checks |
| book-settings | Project | Project platforms and brief |
| network | Project | Feature dependencies and flows |
| saga | Suites | Suite and project lists |

Project artifacts include review threads and Copilot comment proposals.
Project context includes stakeholder readers and revision-checked proposals,
as well as dedicated guidance and Autopilot plan readers and a
revision-checked guidance proposal. Project team selections also have a
reader and a revision-checked proposal. Settings and teams also expose the
global preset catalog and validated proposals. Other page-specific editors
remain open.

Factory has six Copilot page contracts. Contextual tools are defined in
`CopilotPages.cs` and filtered by `CopilotToolDirectory.cs`. Project tools
require a selected project. Settings tools are restricted to settings and
teams. A page may need a selected project before its tools are available.

The `ai_routing` reader is available on Settings and Teams. It returns configured
and effective task routes, active role overrides and paged model capabilities.
Use `task`, `integrationId`, `offset` and `roleOffset` to narrow results.
Endpoints and secret identifiers are excluded. Route proposals require approval
and use the settings revision for conflict detection. The read-only MCP
interface exposes the same reader and optional filters.

Project Copilot exposes `project_evaluation_criteria` and
`project_manager_decisions`. The latter reads saved verdicts, actions and
reviewer scores by run and round. `propose_project_decision` creates a note
for explicit approval and can be undone. It cannot change a work verdict.
The two readers are also available through read-only MCP.
Use `offset` to page activities, then `kind` and `criterionOffset` to page
criteria for one activity. Follow `nextCriterionOffset` while it is present.

Project Copilot also exposes `version_review` and
`propose_file_regeneration`. The reader compares revisions and pages changed
paths or file excerpts. The proposal requests a paid implementation-model
response and requires human approval. Read-only MCP exposes the reader only.
See [version review](version-review.md) for limits and verification gates.

Project Copilot also exposes `autopilot_preferences` and
`propose_autopilot_preferences`. These read and propose defaults for future
sessions. The preview supports approval, rejection and revision-checked undo.
See [project autopilot defaults](autopilot-preferences.md).

See [settings and usage insights](copilot-settings-insights.md) for the read-only tools.
