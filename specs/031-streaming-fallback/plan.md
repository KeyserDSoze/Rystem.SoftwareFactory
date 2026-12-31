# Plan

## Summary

Route streaming attempts in configured order until output begins.

## Technical Context

Use the existing .NET streaming router, document store, xUnit and Playwright.
Keep native tool validation and cancellation behavior.

## Constitution Check

Domain settings remain unchanged. Business checks availability. Infrastructure
handles HTTP and trace persistence. Tests were added before implementation.

## Project Structure

- `src/backend/Infrastructures/AiRouter.cs` handles attempts.
- `src/backend/Business/Copilot.cs` checks streaming availability.
- `tests/backend/StreamingFallbackTests.cs` covers routing behavior.
- `guides/` and `docs/` describe the user flow.

## Complexity Tracking

No new service or dependency is required.
