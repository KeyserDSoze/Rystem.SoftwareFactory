# AI usage and limits

Each configured integration can specify maximum input and output tokens and USD prices per million input and output tokens. The router estimates input size before a request and skips targets above their configured limit. An output limit is sent as `max_tokens` when configured. Verify that the chosen provider and model support that parameter.

The Settings page displays the last 200 provider attempts, their duration, status, reported tokens and estimated cost when both prices and token counts are available. An unknown cost is left blank. Fallback attempts are recorded separately. No prompts or credentials are stored in usage records.

Pricing is configured by the operator and does not represent a provider invoice. Usage records and project snapshots require an operational retention and backup policy.
