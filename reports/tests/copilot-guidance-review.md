# Copilot guidance review

The project guidance tool reads the selected project's text and revision.
The proposal tool stores a pending replacement. Applying and undoing use the
guidance revision, so a concurrent edit produces a conflict. An empty string
clears guidance. Autopilot plan access is read-only.

Tests cover proposal approval, undo, stale revisions and the browser preview.
The shared directory controls tool visibility and settings. Live provider
tool calling and the remaining reference page editors need separate verification.
