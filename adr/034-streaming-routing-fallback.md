# ADR 034: Retry and fall back before streaming output

## Decision

Use the ordered AI route for streaming tool requests. Skip integrations without
native streaming tools. Retry transient HTTP and transport failures within the
configured retry limit, then try the next eligible target. Record each attempt
under the same request trace.

Once a text fragment or completed reply has reached the caller, propagate any
failure. Do not replay the request. Cancellation stops routing immediately.

## Consequences

Retries and fallback may incur provider charges. Tool fragments are buffered until
a complete reply is validated. Streaming remains unavailable for budgeted work.
The final Copilot role needs at least one streaming-capable target.
