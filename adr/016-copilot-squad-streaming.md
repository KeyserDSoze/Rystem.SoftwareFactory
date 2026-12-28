# ADR 016: Stream the final Copilot squad role

## Decision
Run the configured Copilot roles and rounds in order. Use ordinary completions
for internal advice and the existing native tool stream for the final role.
Resolve the final role's target before starting. Drafts cannot execute tools
and are not stored as chat messages.

## Consequences
The final target must support native streaming. Preliminary calls add latency
and provider cost. Context is bounded. The existing proposal approval and
completed-session rules still apply. Streaming cannot fall back after output
starts.
