# GhostWriter comparison

Software Factory implements the book workflow in the software-development
domain. GhostWriter remains an independent TypeScript application. This is a
capability comparison, and each row identifies the remaining differences.

| Capability | Factory implementation | Remaining differences |
| --- | --- | --- |
| Brainstorming | Configurable roles, model routes, editorial candidates and feature hierarchy | Interactive alternatives and voting remain limited |
| Autopilot | Persistent stages, approval gates, call and repair limits, dependency-ordered editorial tests and code | Whole-project verification follows each phase. Non-editorial mode generates whole-project deliverables |
| Squads | Role and stage profiles, reviewers, directors, rounds and score thresholds | No full equivalent of GhostWriter preset inheritance |
| Editorial | Findings, director triage, revisions, approval and forks | Research approval with supplied sources. No automatic source discovery, specialist consultation rounds or automatic multi-branch merge |
| Copilot | Contextual tools, proposals, explicit application, undo and conversation history | Provider-native tool calling, voice and full page-specific handler coverage remain open |
| Context | Ranked project files, search, decision memory and approximate token budgets | No embedding index, cross-repository retrieval or provider-specific tokenizer |
| Versions | Snapshots, comparisons, restoration and GitHub import, new branch and pull request publication | No automatic three-way merge. Binary and sensitive files are excluded from import |
| AI routing | Ordered fallbacks, model limits, configurable retries, usage and estimated pricing | No automatic capability probing, streaming or provider-specific context tier learning |
| Interface | Project, editorial, team, settings, quality, worker and Copilot views | GhostWriter has additional domain-specific screens and interaction patterns |
| Verification | xUnit, Playwright, native VM adapters, registered remote workers and flow mapping | Native SDKs, real hosts and toolchains require separate provisioning. Flow links rely on test name markers |
| Integration | Read-only contextual MCP and CLI | MCP is stateless and has no streaming or mutation tools |
| Settings | GitHub, Google Drive and OneDrive replicas | OAuth token lifecycle and account management remain operator-managed |
| Hosting | Docker, Kubernetes, Cloudflare-compatible HTTPS and GitHub Pages frontend workflow | Pages requires an independently hosted HTTPS API and workers |

See [remote verification](remote-verification.md) and
[repository workflow](repository-workflow.md). The reference GhostWriter
[editorial engine](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/docs/editorial-engine.md),
[pilot stages](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/packages/engine/src/squads/stages.ts)
and [Copilot page registry](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/src/narrarium-site/src/assistant/pages/registry.ts)
provide the comparison points.

Complete parity requires a maintained inventory of behaviors and equivalent
acceptance tests for each item.
