# Copilot preset catalog review

Settings and teams expose a read-only catalog and a proposal tool.
Upserts replace named presets, removals are explicit, and default patches
clear an activity when its value is null. The complete result is validated.

Tests cover approval, undo, stale revisions, invalid inheritance, unknown
override fields, default clearing and native tool schemas. The browser
preview shows changed sections. Live provider behavior remains unverified.
Project selections may reference removed presets and require an update.
