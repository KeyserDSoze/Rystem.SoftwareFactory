# GhostWriter comparison

This is a capability mapping for the software-development domain. The GhostWriter implementation remains an independent TypeScript application. The Factory implementation uses .NET services and React views.

| Capability | Factory implementation | Remaining differences |
| --- | --- | --- |
| Brainstorming | Ordered roles and model routes, stored contributions | No interactive brainstorming room with user-selected alternatives |
| Autopilot | Persistent stage runs, approval gates, call and repair limits, red/green verification | No per-feature dependency scheduler or arbitrary editable execution graph |
| Squads | Stage profiles with creators, reviewers, directors, rounds and score thresholds | No full equivalent of GhostWriter's squad presets and roster inheritance |
| Editorial engine | Independent findings, director triage, revisions, candidate approval, forks | No research approval pipeline, specialist consultation rounds or automatic multi-branch merge |
| Copilot | Scoped read tools, proposals, explicit application, undo and conversation history | No native provider tool-calling protocol, streaming voice or complete page-specific handler catalogue |
| Context | Ranked project files, search, decision memory and approximate token budgets | No embedding index, cross-repository retrieval or provider-specific tokenizer |
| Versions | Project snapshots, file comparisons, editable candidate forks and restoration | No Git branch/commit/PR management or automatic three-way merge |
| AI routing | Ordered fallbacks, model limits, usage and estimated pricing | No automatic model capability probing, streaming or provider-specific context tier learning |
| Interface | Project, editorial, team, settings, quality and Copilot views | GhostWriter has additional domain-specific screens and interaction patterns |
| Verification | xUnit, Playwright, native worker adapters and CI | Native SDKs and real AI providers require separately provisioned environments |
| Settings | GitHub, Google Drive and OneDrive replicas | OAuth token lifecycle and account management remain operator-managed |
| Hosting | Docker, Kubernetes and GitHub Pages frontend workflow | Pages requires an independently hosted HTTPS API and workers |

For the reference architecture see the GhostWriter [editorial engine](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/docs/editorial-engine.md), [pilot stages](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/packages/engine/src/squads/stages.ts) and [Copilot page registry](https://github.com/KeyserDSoze/GhostWriterFramework/blob/main/src/narrarium-site/src/assistant/pages/registry.ts).

A claim of complete parity requires a maintained inventory of behaviors and equivalent acceptance tests for each item. The matrix records the major capabilities and known differences.
