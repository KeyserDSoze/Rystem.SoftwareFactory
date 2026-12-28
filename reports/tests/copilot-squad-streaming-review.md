# Copilot squad streaming review

The previous streaming gate rejected multiple roles or rounds and checked the
first role's target. The configured final role could therefore be unavailable
for streaming even when its target supported it.

The new flow resolves the final target, runs preceding roles through their
configured targets, and passes bounded advice to the final tool-enabled stream.
Only that stream can propose changes. Failed preliminary calls do not save a
conversation. Existing approval controls remain in effect.

The automated tests use fake AI providers. Real provider behavior, latency
and cost depend on the configured integrations. Drafts add calls before the
first visible token. The final streaming target does not fall back.

Visual review also found the streaming checkbox separated from its label by
the global label grid. The shared checkbox label now uses an aligned flex row.
English and Italian screenshots and PDF guides were regenerated.
