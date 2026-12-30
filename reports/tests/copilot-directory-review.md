# Copilot directory review

The directory is rebuilt for each turn. The caller filters tools by context
and preferences before discovery. Native and streamed calls receive only
currently visible schemas. JSON calls are checked against the same set.
Proposal execution still creates a pending proposal.

Tests cover Italian discovery, empty and unrelated queries, native and
streamed discovery, and the JSON protocol with in-memory stores and
simulated AI. The page comparison records the remaining reference gaps.
No live provider was used.
