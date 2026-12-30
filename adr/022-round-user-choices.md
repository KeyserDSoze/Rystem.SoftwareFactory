# ADR 022: Choices at each review round

## Decision

Add an optional loop mode that pauses after a project manager decision when
it contains material choices, including decisions requesting revision.
The existing resolution endpoint records answers. Recommended answers preserve
the verdict and continue through normal acceptance. Other answers require a
new candidate and review, with one extra round allowed at the limit.

## Consequences

The default remains automatic. Research requests take precedence over choices.
Independent acceptance still gates approval. Each question needs two to four
alternatives and a recommendation, with at most five questions per decision.
Autopilot requires explicit resumption after an answer.
