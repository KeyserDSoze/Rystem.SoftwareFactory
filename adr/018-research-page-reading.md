# ADR 018: Explicit research page reading

## Decision
Read only explicitly requested HTTPS pages on exact configured DNS hosts.
Use a direct connection pinned to validated public addresses. Disable
redirects, proxies and cookies. Preserve normal TLS hostname verification.
Limit response size, time and extracted text. Return text for human review.

## Consequences
The feature is disabled until hosts are configured. Dynamic pages and redirects
are unsupported. The application cannot determine whether a source is true.
Network egress controls remain important for deployment-specific routing.
