# Remaining parity work

The [comparison matrix](parity.md) covers 13 areas. Each has implemented
behavior or operational setup, but none is certified as fully equivalent to
every reference behavior. The reference is pinned in the matrix. A percentage
would require a complete, weighted inventory of reference acceptance cases.

The remaining work can be organized into five verification groups. These are
scope estimates, not a calendar commitment.

| Priority | Work | Evidence needed to close |
| --- | --- | --- |
| 1 | Compare project team, brainstorming and autopilot modes with the reference presets and decisions | Before-apply, per-round choices and live project guidance implemented at step boundaries. Cooperative interruption, saved project defaults, evaluation-only runs, additive design completion, field completion, selected design finding resolution and design refinement and rewrite, and selected-file scaffold/test/code modes implemented. Compare remaining modes and live cancellation |
| 2 | Compare Copilot page handlers and contextual tools | Page mapping, scoped discovery, guidance, stakeholder personas, team selection, global preset tools, filtered artifact annotation batches, AI routing, safe settings, usage and review insight readers implemented. Complete remaining dedicated state readers and editors, test tool scope and undo |
| 3 | Complete research, version comparison and context behavior | Excerpt checks implemented with human approval. Search provider fallback and human source assessments are implemented. Model-specific tokenization is implemented for selected vocabularies. Verify live provider counts and reviewer judgments. Selected revision comparison and single-file regeneration implemented |
| 4 | Complete checkpoint and AI routing traces | Chat occurrences, attempts and concurrent requests covered. Streaming fallback before output and embedding traces implemented. Expired trace recovery and manual guarded retention implemented. Verify legacy trace boundaries and retention at production scale |
| 5 | Verify real installations and integrations | Run on provisioned native hosts and a cluster, validate OAuth, AI providers and Pages with a reachable HTTPS API |

A group may require multiple development iterations. The order can change
when deployment dependencies are ready. Automated tests with simulated
providers establish local behavior. Live credentials, SDKs and infrastructure
are needed for the final operational checks. PostgreSQL transaction tests
run in a dedicated CI service job. Production load and failover still require
a provisioned environment.
