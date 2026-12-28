# GhostWriter comparison

Software Factory adapts the book workflow to software development. GhostWriter
remains an independent TypeScript application. This inventory tracks behaviors
and remaining differences.

| Capability | Factory implementation | Remaining differences |
| --- | --- | --- |
| Brainstorming | Configurable roles, model routes, editorial candidates and feature hierarchy | Interactive alternatives remain limited |
| Autopilot | Persistent stages, approval gates, call and repair limits, dependency-ordered editorial tests and code | Whole-project verification follows each phase |
| Squads | Role and stage profiles, independent specialist consultations, reviewers, directors, rounds, score thresholds and reviewer voting | No full equivalent of GhostWriter preset inheritance |
| Editorial | Findings, director triage, revisions, approval, criterion thresholds, specialist consultations and forked candidates | Director research pauses for human approval; no autonomous source verification |
| Copilot | Contextual page contracts, suggestions, scoped tools, proposals, explicit application, undo and conversation history; opt-in native function calling | Voice and full equivalence of domain-specific handlers remain open |
| Research | Director requests, explicit public search via optional Brave integration, source approval and project-scoped evidence | No page extraction, provider-independent search or automatic fact verification |
| Context | Ranked project files, search, decision memory and approximate token budgets | No embedding index, cross-repository retrieval or provider-specific tokenizer |
| Versions | Snapshots, comparisons, restoration, file forks, three-way merge previews and explicit conflict resolution; GitHub import and publication | Design and platform merges require manual reconciliation. Binary and sensitive files are excluded from import |
| AI routing | Ordered fallbacks, model limits, retries, usage, estimated pricing and native tool opt-in | No automatic capability probing, streaming or provider-specific context tier learning |
| Interface | Project, editorial, team, settings, quality, worker and Copilot views | GhostWriter has additional domain-specific screens and interaction patterns |
| Verification | xUnit, Playwright, native VM adapters, registered remote workers and flow mapping | Native SDKs, real hosts and toolchains require separate provisioning. Flow links rely on test name markers |
| Integration | Read-only contextual MCP and CLI | MCP is stateless and has no streaming or mutation tools |
| Settings | GitHub, Google Drive and OneDrive replicas | OAuth token lifecycle and account management remain operator-managed |
| Hosting | Docker, Kubernetes, Cloudflare-compatible HTTPS and GitHub Pages frontend workflow | Pages requires an independently hosted HTTPS API and workers |

See [remote verification](remote-verification.md), [Copilot](copilot.md),
[editorial](editorial.md) and [repository workflow](repository-workflow.md).
The reference GhostWriter [editorial engine](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/docs/editorial-engine.md),
[pilot stages](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/packages/engine/src/squads/stages.ts)
and [Copilot page registry](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/src/narrarium-site/src/assistant/pages/registry.ts)
provide comparison points.

Complete parity requires a maintained inventory of behaviors and equivalent
acceptance tests for each item.
