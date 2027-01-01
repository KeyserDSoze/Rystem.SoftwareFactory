# Complete design fields

In the project team workspace, select **Complete design fields** while the
design awaits approval. Choose a feature scope to limit work to that feature
and its descendants, or select the whole project. The creator proposes appended
acceptance criteria, test flows or dependencies.

The proposal must preserve feature IDs, names, descriptions, hierarchy and
all existing entries in their original order. At least one entry must be added.
New criteria cannot duplicate existing criteria. The usual design validation
checks flow references, unique flow IDs and dependency cycles. Generation,
forking and application all enforce these rules. A stale project revision
invalidates the session.

Review the proposal and project manager decision before applying it. The API
accepts `mode: "complete-fields"` for design in `DesignReady`. This mode does
not rewrite existing text, add features or modify code and tests. Use design
completion for new features, or design resolution to address selected findings.
Autopilot does not start field completion automatically.
