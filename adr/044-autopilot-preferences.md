# Project autopilot defaults

Store defaults separately from session state. A session copies its options at
start, so edits affect future sessions only. Keep the existing explicit start
contract and offer a start-saved endpoint for clients that use the defaults.

Copilot proposals carry the preference revision. Apply and undo write the
proposal and preferences in one guarded document batch. Revision zero means
create only when absent. A conflicting decision or preference edit rejects
the entire batch.
