# AI request traces

A user inspecting AI usage must be able to identify all attempts belonging to
one chat request, including retries, skipped tool targets and fallback targets.
Concurrent requests with the same input must have distinct identifiers.

Each trace includes the task, mode, start and finish times, outcome and ordered
attempt metadata. Attempt metadata includes target and attempt indices, send
status, retry decision, duration and the usage identifier when available.
Do not store prompts, responses, endpoint URLs or credentials.

The Settings page displays recent traces and can open a trace associated with
a selected usage record. Trace recording must not interrupt provider execution.
