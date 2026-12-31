# Embedding request traces

**Status**: Implemented

## User Scenarios & Testing

### User Story 1 - Inspect a batch (P1)

An operator opens Settings to inspect an embedding request and its provider
usage. The request ID links the batch to its single attempt.

**Acceptance**: A successful batch has one linked usage record and trace.

### Edge Cases

Invalid configuration and cancellation are recorded without a provider call.
Provider failure records its status. Input texts and vectors are excluded.

## Requirements

### Functional Requirements

- Use the existing request trace and usage records.
- Retain the configured embedding model and outcome.
- Preserve the single integration behavior.

## Success Criteria

- Successful and failed batches can be found by request ID.
- No input text or vector appears in a trace.

## Assumptions

Recording is best effort. Older usage records may lack request IDs.
