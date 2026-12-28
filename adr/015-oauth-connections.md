# OAuth connections for deployment integrations

## Decision

Use confidential server-side authorization code flows for GitHub, Google
Drive and OneDrive. Store encrypted tokens in the shared document store.
Use short-lived single-use state, PKCE where supported, and revision-checked
leases to serialize refresh token rotation across API replicas. Keep static
server tokens as a fallback when no OAuth connection exists.

## Consequences

The deployment needs registered clients, publicly reachable callbacks and a
stable shared encryption key. Provider consent can grant broad file access.
Disconnect removes local tokens and does not revoke the provider grant or
remove static fallback credentials. Operators must protect callback logs.
