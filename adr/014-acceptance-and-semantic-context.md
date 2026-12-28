# Separate acceptance and semantic context

## Decision

Resolve an optional independent acceptance lineup and budget from the selected
team preset when a work run starts. The creation manager decides first. The
acceptance manager then evaluates the candidate and independent reviews.
A rejected candidate returns to creation until either round limit is reached.

Reserve the configured maximum cost before each provider attempt when a cost
budget is active. Retain the reservation if actual usage is unknown. Price and
token caps must be configured for each usable target. Monetary limits depend on
the configured prices and provider usage reports.

Store a bounded, revisioned embedding index per project and model configuration.
Building and using it require explicit configuration. Suite retrieval is
restricted to projects in the same suite. Budgeted work uses local context.

## Consequences

Independent acceptance adds calls and latency. Indexing and querying can send
project content to the selected provider. Sensitive paths are filtered but
content still needs review. Rebuild stale indexes explicitly.
