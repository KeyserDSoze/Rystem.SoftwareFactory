# Work interruption

Cancel a running team step using its current revision. Propagate cancellation
to the provider and reject late writes. Stop Autopilot without cancelling its
work run, and allow resumption after an active lease is released. Preserve
already completed work and report conflicts on stale revisions.
