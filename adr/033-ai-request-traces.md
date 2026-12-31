# ADR 033: Group AI attempts by request

## Decision

Assign a new identifier to each logical text, tool or streaming chat request.
Store its target indices, attempts, outcomes and links to usage records in a
separate document. Preserve the identifier in successful execution provenance.
Expose the last 200 traces and lookup by identifier in Settings and the API.

## Consequences

Recording is best effort so a storage failure cannot prevent a provider call.
A process failure can leave a trace running. No prompt, response, URL or secret
is recorded in the trace. Integration and model names are operator-supplied
metadata. Streaming currently uses the first target only. Embedding requests
remain in usage records and are outside this trace contract.
