# ADR 035: Trace embedding requests

## Decision

Create a request trace for each embedding batch. Link the provider usage record
and record the configured embedding model, outcome and duration. Record
configuration failures and cancellations without storing input text or vectors.

## Consequences

Embeddings use the single configured integration. The trace is best effort and
does not introduce retries. Older embedding usage records have no request ID.
