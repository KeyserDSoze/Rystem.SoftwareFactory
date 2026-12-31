# Streaming fallback

**Status**: Implemented

## User Scenarios & Testing

### User Story 1 - Recover before output (P1)

An operator configures multiple streaming targets. When one is unavailable
before output, the router retries transient failures and tries the next
eligible target.

**Acceptance**: A 429 followed by success records two linked attempts.
A permanent HTTP error advances without retrying the same target.

### User Story 2 - Preserve partial output (P2)

A user receives a text fragment and the stream fails. The failure is reported
without replay, and the conversation is not saved as complete.

**Acceptance**: Only one provider call is made after text is delivered.

### Edge Cases

Unsupported targets are skipped. Cancellation stops routing. Tool fragments
are buffered until the complete reply is validated.

## Requirements

### Functional Requirements

- Record each target and retry under the request trace.
- Respect configured retry limits and capped Retry-After delays.
- Require at least one target with native streaming tools for Copilot.

## Success Criteria

- A pre-output transient failure can recover within the configured retry limit.
- A failure after output causes zero additional provider calls.

## Assumptions

Streaming remains unavailable for budgeted work. Provider calls can incur cost.
