# ADR 019: Checkpoint provenance

## Decision
Persist the successful attempt ID, integration ID, configured model and
provider type with each new project squad checkpoint. Return this metadata
from the history endpoint. Keep it optional for existing checkpoints and
routers that do not expose provenance.

## Consequences
A route change leaves the original source intact. The usage record contains
tokens, duration and estimated cost when available. Usage recording is best
effort, so a source ID can exist without its usage record. The model is the
configured model or deployment name. Provider aliases may resolve differently.
No endpoint, credential or prompt is included in source metadata.
