# Copilot team selection review

The project-scoped reader exposes selected IDs and available resolved
presets. The proposal replaces the project selection only after approval.
The assignment service validates the preset and activity on save.

Tests cover approval, undo, invalid selections, stale revisions and clearing
a removed preset. Browser tests cover the proposal preview and undo. Existing
runs retain their original lineup. Live provider tool calling remains to be
verified in a configured environment.
