# ADR 021: Contextual Copilot tool discovery

## Decision

Start each turn with the current page's tools and the global project and
suite lists. Provide tools_of to discover additional permitted tools by
subject in English or Italian. Use the same directory for JSON, native and
streamed responses. Keep discovered tools only for the current turn.

## Consequences

Discovery returns at most twelve definitions per call. Disabled tools and
tools without the required context cannot be discovered or executed. The
existing six-round limit still applies. Proposals require user approval.
Subject matching is deterministic and may miss indirect references. The
reference application's individual page state readers have not all been
implemented in Factory.
