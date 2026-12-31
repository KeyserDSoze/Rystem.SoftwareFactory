# ADR 040: Review and regenerate a selected file from version history

## Decision

Compare two revisions using stored snapshots and the current project. AI
explanations receive bounded change metadata and the optionally selected file.
A regeneration request uses the historical and current contents of one
existing test or implementation file. Save the result as a revision-checked
proposal for human approval and retain its decision history.

## Consequences

Applying a test change invalidates red and green verification. Applying an
implementation change requires existing red evidence and invalidates green
and review. Undo restores the previous project only while its revision still
matches. Sensitive file paths are excluded from AI input. Users should review
file contents for secrets before sending them to a configured provider.
