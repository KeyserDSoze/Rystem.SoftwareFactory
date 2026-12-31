# Copilot page comparison

The reference is [GhostWriter's page registry](https://github.com/KeyserDSoze/GhostWriterFramework/blob/b05d1356913ac2e94ec1248f3cc9df881c716ef9/src/narrarium-site/src/assistant/pages/registry.ts).
Factory adapts the book workflow to software. A mapping below identifies the
closest current context. It does not certify equivalent state readers or
editing tools for each reference page.

| Reference page | Factory context | Remaining difference |
| --- | --- | --- |
| readers | Project team | Project stakeholder personas, goals and constraints |
| ghostwriters | Teams | Role instructions and model targets |
| director | Project team | Project manager decisions and acceptance |
| evaluation-style | Teams / project team | Review criteria configuration |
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
| autopilot | Project | Autopilot status |
| research | Project | Research notes |
| app-state | Settings | Routing reader and proposals available. Other settings editors remain open |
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
