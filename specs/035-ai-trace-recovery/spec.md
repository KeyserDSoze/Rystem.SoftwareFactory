# AI trace recovery

## User scenarios

### Inspect an interrupted request

An operator opens Settings and expands an interrupted request. The last
heartbeat, recovery time and possibly dispatched attempt are visible. The
provider outcome and actual finish time remain unknown.

### Keep active requests safe

A running request renews its lease. A recovery worker only marks an expired
lease interrupted after a clock-skew allowance. A concurrent renewal or finish
wins through revision checking. Legacy traces without leases are left alone.

### Edge cases

A process may stop after persisting dispatch intent and before sending.
Recovery never retries the request or invents a provider result. Trace writes
remain best effort and storage failure can leave missing information.

## Requirements

- Record dispatch intent for text, tool, streaming and embedding requests.
- Renew active traces while a request is running.
- Recover expired traces without overwriting newer revisions.
- Exclude prompts, responses, endpoints and secrets from traces.

## Success criteria

- Live and legacy traces are not recovered.
- A stale trace retains its pending attempt and has no invented finish time.
- Concurrent recovery or renewal does not overwrite a newer revision.
