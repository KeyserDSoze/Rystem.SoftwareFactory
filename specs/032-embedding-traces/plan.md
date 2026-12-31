# Plan

## Summary

Link embedding batches to the existing request trace recorder.

## Technical Context

Use the existing document store and xUnit HTTP simulations.

## Constitution Check

Infrastructure records metadata through the existing business ports. Tests
were added before implementation. Credentials and input are excluded.

## Project Structure

- `src/backend/Infrastructures/AiRouter.cs` wraps embedding calls.
- `tests/backend/EmbeddingTraceTests.cs` covers outcomes and cancellation.
- `docs/ai-usage.md` describes trace visibility.

## Complexity Tracking

No new service or dependency is required.
