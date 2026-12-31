# AI history retention

Settings includes a manual retention workflow for AI usage and request traces.
No records are deleted automatically. Choose a retention period from 30 to
3,650 days and preview eligible records. The preview shows the oldest 100
eligible records at most. Select individual records, type `DELETE AI HISTORY`
and confirm deletion. Repeat the preview to process another batch.

Only completed records older than the UTC cutoff are eligible. Running or
unclassified traces, unknown usage statuses and usage linked to a running
request are preserved. An interrupted trace is eligible only after its
recovery timestamp. The server rechecks age, status and revisions before
deleting. A stale selection rejects the entire batch.

Deletion is permanent. Checkpoint provenance can retain an ID whose usage or
trace is no longer available. Removing usage can also affect future token
estimation. Back up or export records needed for accounting or investigations
before deletion. Each successful batch stores a receipt with the cutoff and
selected IDs and revisions in the `ai-history-purge` document kind. Receipts
are not removed by this workflow.

The administrator API provides `POST /api/ai/retention/preview` with `days`
and `POST /api/ai/retention/purge` with `days`, `selections` and the exact
confirmation string. Each selection contains `kind` (trace or usage), `id`
and `revision`. The API recalculates the cutoff at execution time. All
deletions and the receipt are committed atomically. PostgreSQL and in-memory
stores support the workflow. Other stores must implement the retention
interface explicitly.

This feature does not manage backups, provider-side records or project
snapshots. Set the retention period according to your operational and legal
requirements.
