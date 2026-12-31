# Research source checks

## Scenarios

### Review a finding

A user checks a pending source against its retrieved page excerpt. The finding
remains pending until a person approves or rejects it. A check records the
result, time and excerpt hash.

### Resolve a project manager request

A user checks the proposed evidence before approving a research request.
When the text matches, approval rechecks the source and records the result.
A mismatch or failed fetch leaves the request unresolved. Manual approval
remains available when the user has reviewed evidence independently.

### Boundaries

Only the existing allowlisted HTTPS page reader may fetch a source. The check
compares whitespace-normalized, case-sensitive text in the retrieved excerpt.
A match does not establish accuracy or reliability. Text outside the excerpt
can be reported as not found.

## Requirements

- Reject stale revisions and checks on completed findings.
- Retain per-source results with the finding.
- Never send a search query or read a page automatically.
- Recheck opted-in evidence before approving a manager request.
