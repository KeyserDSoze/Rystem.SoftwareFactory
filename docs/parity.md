# GhostWriter comparison

Software Factory adapts the book workflow to software development. GhostWriter
remains an independent TypeScript application. This inventory tracks behaviors
and remaining differences.

| Capability | Factory implementation | Remaining differences |
| --- | --- | --- |
| Brainstorming | Configurable roles, model routes, work candidates and feature hierarchy | Users can select ideas before creation and fork candidates |
| Autopilot | Persistent stages, approval gates, call and repair limits, dependency-ordered tests and code | Whole-project verification follows each phase |
| Software roles | Catalog of software contributors, configurable AI targets and project manager assignments | Catalog roles require explicit assignment |
| Squads | Role and stage profiles, independent specialist consultations, reviewers, project managers, rounds, score thresholds and reviewer voting | Inherited presets, project overrides, independent acceptance and per-preset budgets |
| Project team decisions | Findings, project manager decisions, revisions, approval, criterion thresholds, specialist consultations and forked candidates | Project manager research pauses for human approval; no autonomous source verification |
| Copilot | Contextual page contracts, suggestions, scoped tools, proposals, explicit application, undo and conversation history; opt-in native function calling | Browser-dependent voice and project tools are available. Reference-specific handlers still differ |
| Research | Project manager requests, explicit public search via optional Brave integration, source approval and project-scoped evidence | No page extraction, provider-independent search or automatic fact verification |
| Context | Ranked project files, search, decision memory and approximate token budgets | Optional revisioned semantic indexes and same-suite retrieval. Provider-specific tokenizers remain open |
| Versions | Snapshots, comparisons, restoration, design and file forks, three-way merge previews and explicit conflict resolution; GitHub import and publication | Design merges resolve top-level feature subtrees and platform changes. Binary and sensitive files are excluded from import |
| AI routing | Ordered fallbacks, model limits, retries, usage, estimated pricing and native tool opt-in | Opt-in native Copilot streaming supports a single role and round. Provider metadata and optional tool probes are available. Token estimates learn from reported usage; exact provider tokenizers remain open |
| Interface | Project, work, team, settings, quality, worker and Copilot views | GhostWriter has additional domain-specific screens and interaction patterns |
| Verification | xUnit, Playwright, native VM adapters, registered remote workers and flow mapping | Native SDKs, real hosts and toolchains require separate provisioning. Flow links rely on test name markers |
| Integration | Read-only contextual MCP and CLI | MCP is stateless and has no streaming or mutation tools |
| Settings | GitHub, Google Drive and OneDrive replicas | Optional server-side OAuth with encrypted tokens and refresh |
| Hosting | Docker, Kubernetes, Cloudflare-compatible HTTPS and GitHub Pages frontend workflow | Pages requires an independently hosted HTTPS API and workers |

See [remote verification](remote-verification.md), [Copilot](copilot.md),
[project team](project-work.md), [team presets](team-presets.md) and [repository workflow](repository-workflow.md). See [semantic context](semantic-context.md).
The reference GhostWriter [editorial engine](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/docs/editorial-engine.md),
[pilot stages](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/packages/engine/src/squads/stages.ts)
and [Copilot page registry](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/src/narrarium-site/src/assistant/pages/registry.ts)
provide comparison points.

Complete parity requires a maintained inventory of behaviors and equivalent
acceptance tests for each item.

## Verification boundaries

The capability probe is operator initiated. It reports compatible catalog
metadata and can test native tools with a small paid request. Azure catalog
metadata is skipped because deployment names can differ from model names.
Context calibration uses reported usage. Exact model tokenizers remain open.
OAuth requires registered provider applications, callback URLs and a shared
encryption key. Static server tokens remain available as a fallback. See
[OAuth connections](oauth-connections.md). Native SDK and VM validation requires
provisioned hosts. The matrix describes functional coverage and does not imply
pixel or provider equivalence.
