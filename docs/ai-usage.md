# AI usage and limits

Each configured integration can specify maximum input and output tokens and USD prices per million input and output tokens. The router estimates input size before a request and skips targets above their configured limit. An output limit is sent as `max_tokens` when configured. Verify that the chosen provider and model support that parameter.

The Settings page displays the last 200 provider attempts, their duration, status, reported tokens and estimated cost when both prices and token counts are available. An unknown cost is left blank. Fallback attempts are recorded separately. No prompts or credentials are stored in usage records.

Pricing is configured by the operator and does not represent a provider invoice. Usage records and project snapshots require an operational retention and backup policy. See [AI history retention](ai-history-retention.md) for the manual cleanup workflow.

Each integration can set `maxRetries` from zero to three. The router retries
connection failures, timeouts, HTTP 408, 429 and server errors before moving to
the next configured target. Each attempt is recorded. A numeric Retry-After
delay is capped at ten seconds. Other errors move directly to the next target.
Retries can incur additional provider charges.

## Capability checks and token estimates

Settings can read model metadata from compatible model catalogs. Azure
deployment names do not reliably identify catalog models, so catalog lookup is
skipped for Azure. An optional tool check sends a small paid chat request.
A tool is confirmed only when the model actually returns the expected call.
The checks do not change routing or enable features automatically.

Context estimates use a character heuristic calibrated against up to 20 recent
successful requests for the same integration and model. At least three samples
are required. The maximum observed ratio is bounded between 1 and 4. Provider
tokenization can still differ. Configured token limits remain operator-managed.

## Project checkpoints

Squad responses are keyed by project revision, task, role, round, prompt and
input. Changing the AI route or token limits alone reuses the saved response.
A changed revision or prompt creates a new request. To reuse an older
configuration-dependent checkpoint, first resume with its original settings.
The resulting alias allows later route changes without duplicating history.

This applies to project squad checkpoints. Interactive Copilot conversations
and project-team work runs have their own persistence. Concurrent requests may
both reach the provider before a checkpoint is saved. Usage records track
provider attempts separately.

New project squad checkpoints also retain the successful attempt ID,
integration ID, configured model and provider type. The project history shows
this source even after routing changes. The View usage action opens the attempt by ID, including attempts outside
the latest 200. The ID corresponds to the usage record when recording succeeded. Older checkpoints show an unknown
source. Usage recording is best effort, and the settings view lists only the
last 200 attempts. The model name is the configured name or deployment alias.

## Request traces

In Settings, expand Request traces to inspect the last 200 logical AI
requests. Expand a request to see target and retry indices, status, duration
and whether an attempt was sent. Indices start at zero. Selecting usage from
a checkpoint also looks up its request trace when an identifier was saved,
even if it is outside the recent list.

The API exposes `GET /api/ai/traces` and `GET /api/ai/traces/{id}`.
Text, tool and streaming calls can retry and move to another target. Streaming
only retries or changes target before output reaches the caller. A failure
after output is propagated without replay. Streaming skips targets without
native streaming tools. Embedding batches use the configured embedding
integration and have a single traced attempt. Older records may have no
request identifier.

Trace writes are best effort. A crash or storage failure can leave a partial
or missing trace. Prompts, responses, endpoint URLs and credentials are
excluded. Operators can use the manual [retention workflow](ai-history-retention.md) for usage and traces.

## Interrupted requests

New running traces have a two-minute lease renewed every 20 seconds. A worker
checks for expired leases every 30 seconds and allows 30 seconds for clock
skew. It marks an expired trace interrupted using its revision. Concurrent
renewal or completion prevents the stale update. PostgreSQL indexes running
traces. Keep replica clocks synchronized.

A pending attempt was recorded before dispatch. Delivery and provider outcome
may be unknown after a crash. Recovery records its observation time, leaves the
actual finish time unknown and never replays the request. Older traces without
leases remain unchanged. A prolonged process pause or storage failure can also
leave an uncertain trace.
