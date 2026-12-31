# ADR 039: Check research evidence against page excerpts

## Decision

Use the existing allowlisted page reader for explicit source checks. Compare
the supplied evidence with the retrieved excerpt after whitespace normalization.
Store the result, observation time and SHA-256 of the excerpt in the finding.
A project manager request can be checked in advance and rechecked on approval.

## Consequences

The check establishes text presence in a bounded excerpt. It cannot establish
the truth or authority of a claim. A match can change between checks, and
sources outside the reader allowlist require independent review. Failed
requests do not create an approved finding. Manual approval remains available.
