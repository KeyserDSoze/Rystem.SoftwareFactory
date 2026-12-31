# ADR 043 — Explicit research provider routing

## Decision

Allow an ordered server-configured list of Brave and Tavily search providers.
Default to Brave only. Show the configured order to the user and require it
to match at dispatch. Fall back on transient failures and authentication
failures. Never fall back for an empty successful result or a rejected query.

## Consequences

A query can be shared with each configured provider and can incur multiple
charges. Search results carry an informational provider label. Provider labels
submitted with notes remain client-controlled. Existing source checks and
human approval continue to govern evidence.
