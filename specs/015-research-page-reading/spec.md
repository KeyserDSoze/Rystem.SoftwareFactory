# Explicit research page reading

## Goal
Allow an operator to read a public source page for a research finding.

## Acceptance
- Only explicitly requested HTTPS pages on exact configured hosts are read.
- Reject nonpublic DNS answers, redirects, unsupported content and oversized responses.
- Pin connections to validated addresses while retaining TLS hostname verification.
- Return bounded plain text for review. Approval remains a separate action.
- Do not automatically fetch search results or send page text to an AI.
