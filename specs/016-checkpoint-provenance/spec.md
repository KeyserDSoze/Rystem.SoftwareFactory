# Checkpoint provenance

## Goal
Show which configured integration and model produced each completed project
squad response, including responses obtained through fallback.

## Acceptance
- Store the successful attempt's usage ID, integration ID, model and provider.
- Reusing a checkpoint preserves its original source without another AI call.
- Older checkpoints and routers without provenance remain readable as unknown.
- Do not store credentials, endpoints or prompts in the source metadata.
- Show the source in project history and link its ID to usage records.
