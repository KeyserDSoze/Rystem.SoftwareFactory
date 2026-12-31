# Live guidance review

A step reads guidance once before the AI call. A concurrent edit cannot change
that call. The next step reads the new revision. History records changes on
successful steps, with text and the first call number. A fork starts its own
history. Revision checks still protect edits.

Tests cover scope, stale edits, changes between steps and edits during a
simulated provider call. Browser tests cover the editor and history display.
Live provider adherence and cancellation of in-flight calls remain unverified.
