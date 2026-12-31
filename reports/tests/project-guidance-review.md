# Project guidance review

Guidance is scoped to an existing project and stored with a revision.
A new team run captures the text and revision; subsequent edits do not change
that run. The context endpoint exposes current guidance, while each team step
uses the captured copy. Direct generation reads the latest saved text.

Tests cover isolation, stale revisions, clearing, length limits and the
snapshot passed to a simulated provider. Browser coverage exercises saving
and reloading. Guidance is sent to configured providers. Live model
compliance has not been verified.
