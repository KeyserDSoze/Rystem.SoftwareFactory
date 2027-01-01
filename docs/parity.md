# GhostWriter comparison

This inventory maps reference behavior to software development workflows.
GhostWriter's book-specific screens and terminology are intentionally adapted.
The comparison uses [GhostWriter revision b05d135](https://github.com/KeyserDSoze/GhostWriterFramework/tree/b05d1356913ac2e94ec1248f3cc9df881c716ef9).
Evidence links identify automated tests of Factory behavior. They do not prove
full equivalence with every reference handler or real provider.

| Area | Factory coverage | Evidence | Remaining work or boundary |
| --- | --- | --- | --- |
| Brainstorming | Roles, alternatives, selection before creation and forks | [Acceptance tests](../tests/backend/AcceptanceBudgetTests.cs), [work tests](../tests/backend/ProjectWorkTests.cs) | Compare remaining reference modes individually. |
| Autopilot and team | Design, scaffold, tests, code, review, gates, role routing, voting, independent acceptance and optional before-apply and per-round choices, project guidance | [Workflow tests](../tests/backend/FactoryWorkflowTests.cs), [team tests](../tests/backend/ProjectWorkTests.cs), [presets](../tests/backend/ProjectTeamPresetTests.cs) | Saved project defaults, evaluation-only sessions, additive design completion, selected design finding resolution and Copilot proposals are supported. Live guidance and cooperative interruption are supported. Provider cancellation and remaining reference modes need live verification. End-to-end operation depends on configured AI and a trusted verification worker. |
| Checkpoints | Revision-scoped squad responses survive route changes, with legacy aliases and successful-attempt provenance | [Identity tests](../tests/backend/CheckpointIdentityTests.cs), [provenance tests](../tests/backend/CheckpointProvenanceTests.cs) | Legacy entries require the original settings for discovery. Chat and embedding requests are traced. Expired leased traces are recovered with unknown outcomes. Manual retention supports guarded batch deletion with receipts. Legacy traces without leases remain unclassified. |
| Copilot | Page contracts, scoped discovery in all response modes, proposals, undo, voice, squad streaming, project guidance, stakeholder personas, team selection, global preset, AI routing and settings/usage readers, review criteria and manager decision readers, decision note proposals and filtered artifact review batches | [Copilot tests](../tests/backend/CopilotTests.cs), [streaming tests](../tests/backend/CopilotSquadStreamingTests.cs), [browser tests](../tests/frontend/copilot.spec.ts) | [Page mapping](copilot-pages.md) identifies missing dedicated state readers and editors. Streaming can fall back before output begins. |
| Research | Ordered Brave and Tavily search, explicit allowlisted page reading, supplied evidence, synthesis, recorded excerpt checks, human reliability assessments and approval | [Research tests](../tests/backend/ResearchTests.cs), [specialist tests](../tests/backend/SpecialistResearchTests.cs), [page tests](../tests/backend/ResearchPageTests.cs) | Live provider verification and independent validation of reviewer judgments remain open. Page reading excludes redirects and browser rendering. |
| Context | Lexical ranking, optional revisioned embeddings and suite search | [Index tests](../tests/backend/SemanticIndexTests.cs) | Local tokenizers cover selected model families with explicit overrides. Other models use a fallback. Embeddings require explicit configuration. |
| Versions | Snapshots, forks, three-way design and file merges, selected revision comparison and approved single-file AI regeneration, including Copilot tools | [Design tests](../tests/backend/DesignMergeTests.cs), [text tests](../tests/backend/ThreeWayMergeTests.cs) | AI advice and proposals require human review. Full-project regeneration and binary imports remain excluded. |
| AI routing | Ordered fallback, retry, usage, budgets and capability probes | [Router tests](../tests/backend/AiRouterTests.cs), [budget tests](../tests/backend/AcceptanceBudgetTests.cs), [streaming tests](../tests/backend/StreamingFallbackTests.cs), [embedding tests](../tests/backend/EmbeddingTraceTests.cs) | Chat traces cover retries and fallback. Model-aware counts include estimated chat framing. Streaming fallback stops after output. Embeddings use one configured integration. |
| Interface | Project, team, settings, quality, worker and Copilot views | [Browser tests](../tests/frontend/shell.spec.ts), [guide captures](../tests/frontend) | Reference-specific screens and interactions need a separate comparison. |
| Verification | xUnit, Playwright, native adapters, remote workers and flow mapping | [Worker tests](../tests/backend/RemoteWorkerTests.cs), [platform guide](platforms.md) | Real native SDKs, VM hosts and toolchains require provisioned machines. Flow mapping uses test name markers. |
| Integration | Read-only contextual MCP and CLI | [MCP tests](../tests/backend/McpTests.cs) | MCP is stateless and has no streaming or mutation tools. |
| Settings | GitHub, Google Drive and OneDrive OAuth and static tokens | [OAuth tests](../tests/backend/OAuthConnectionsTests.cs) | Live consent and renewal require registered applications. |
| Hosting | Docker, Kubernetes and Pages frontend deployment | [Operations](operations.md), [Pages](pages.md) | Pages requires a separately reachable HTTPS API. Validate deployment and scaling on the target cluster. |

Reference comparison points include the [engine](https://github.com/KeyserDSoze/GhostWriterFramework/blob/b05d1356913ac2e94ec1248f3cc9df881c716ef9/docs/editorial-engine.md),
[checkpoints](https://github.com/KeyserDSoze/GhostWriterFramework/blob/b05d1356913ac2e94ec1248f3cc9df881c716ef9/docs/checkpoints.md),
[research](https://github.com/KeyserDSoze/GhostWriterFramework/blob/b05d1356913ac2e94ec1248f3cc9df881c716ef9/docs/researchers.md)
and [page registry](https://github.com/KeyserDSoze/GhostWriterFramework/blob/b05d1356913ac2e94ec1248f3cc9df881c716ef9/src/narrarium-site/src/assistant/pages/registry.ts).

See [research page reading](research-pages.md), [checkpoint review](../reports/tests/checkpoint-review.md),
[Copilot](copilot.md), [project team](project-work.md),
[team presets](team-presets.md), [repository workflow](repository-workflow.md)
and [semantic context](semantic-context.md).

Complete parity requires a maintained inventory of behaviors and equivalent
acceptance tests for each item. Live provider and native host checks remain
separate from automated tests using simulated services.

See the [remaining work roadmap](parity-roadmap.md) and [provenance review](../reports/tests/checkpoint-provenance-review.md).

See the [project choices review](../reports/tests/project-choices-review.md).

See the [work interruption review](../reports/tests/work-interruption-review.md)
for cancellation tests and operational limitations.

See the [Copilot guidance review](../reports/tests/copilot-guidance-review.md).

See the [team selection review](../reports/tests/copilot-team-selection-review.md).

See the [preset catalog review](../reports/tests/copilot-preset-catalog-review.md).

See the [stakeholder review](../reports/tests/project-stakeholders-review.md).

See the [artifact annotation review](../reports/tests/artifact-annotations-review.md).

See the [annotation batch review](../reports/tests/annotation-batches-review.md).

See the [PostgreSQL verification](postgres-verification.md) and
[transaction review](../reports/tests/postgres-transactions-review.md) for
the real-database CI coverage and local opt-in.

See [AI request traces](ai-usage.md#request-traces) and the [routing review](../reports/tests/ai-request-traces-review.md).

See the [AI routing tool review](../reports/tests/copilot-ai-routing-review.md).

See the [review insights tests](../reports/tests/copilot-review-insights.md).

See [trace recovery verification](../reports/tests/ai-trace-recovery.md).

See [source check verification](../reports/tests/research-source-checks.md).

See [version review](version-review.md) and its [verification](../reports/tests/version-review.md).

See the [Copilot version review verification](../reports/tests/copilot-version-review.md).

See [AI history retention](ai-history-retention.md) and its [verification](../reports/tests/ai-history-retention.md).

See [research provider routing](research-providers.md) and its [verification](../reports/tests/research-provider-routing.md).

See [autopilot defaults](autopilot-preferences.md) and the [verification review](../reports/tests/autopilot-preferences.md).

See [source reliability verification](../reports/tests/source-reliability.md).

See [model token estimates](model-tokenizers.md) and [verification](../reports/tests/model-tokenizers.md).

See the [settings insights verification](../reports/tests/copilot-settings-insights.md).

See [project evaluation](project-evaluation.md) and its [verification](../reports/tests/project-evaluation.md).

See [design completion](design-completion.md) and its [verification](../reports/tests/design-completion.md).

See [design finding resolution](design-resolution.md) and its [verification](../reports/tests/design-resolution.md).

See [design field completion](design-field-completion.md) and its [verification](../reports/tests/design-field-completion.md).

See [design revision](design-revision.md) and its [verification](../reports/tests/design-revision.md).

See [selected-file work](artifact-work-modes.md) and its [verification](../reports/tests/artifact-work-modes.md).
