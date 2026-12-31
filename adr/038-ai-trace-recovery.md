# ADR 038: Recover expired AI request traces

## Decision

Store a two-minute lease and refresh it every 20 seconds while the request
runs. Before an HTTP dispatch, persist its metadata as a pending attempt.
A background worker checks running traces every 30 seconds. After expiry and
a 30-second clock-skew allowance, it marks the trace interrupted using the
document revision. PostgreSQL uses a partial index for running traces.

## Consequences

The recovered timestamp is the observation time. The actual finish time
remains unknown. A pending attempt indicates a possible dispatch with unknown
provider outcome. Completed attempts retain their recorded outcomes. Recovery
never replays requests. A renewed or completed revision
wins against a stale recovery write. Older traces without leases remain
unchanged. Storage failures and long process pauses can still leave incomplete
or uncertain records. Keep clocks synchronized across replicas.
