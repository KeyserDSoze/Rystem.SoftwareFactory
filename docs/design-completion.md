# Complete a saved design

When a design is awaiting approval, select **Complete design** in the project
team workspace. Select a feature scope to add subfeatures within it, or use
the whole project to add top-level features and subfeatures.

The creator receives the saved features. Existing fields and sibling order
must remain unchanged. New siblings are appended. At least one addition is
required. Changes, removals and reordering are rejected on generation, fork
and application. The ordinary review, project manager and approval gates
still apply. Concurrent project edits invalidate the work session.

The API accepts `mode: "complete"` for design in `DesignReady`. This mode
does not fill individual fields or modify code and tests. Use [field completion](design-field-completion.md) to append criteria, flows and dependencies, or design resolution to revise existing fields. Autopilot does not start completion itself.
