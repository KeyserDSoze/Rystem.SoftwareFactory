# Copilot settings and usage insights

On Settings and AI teams, ask Copilot to summarize application settings or
AI costs. The `app_settings` reader returns a revision, language, counts,
known disabled tools and semantic context flags. It excludes endpoints,
secret identifiers and credentials. Use `ai_routing` for model and route
details.

The `ai_usage_insights` reader summarizes retained provider attempts. Its
default period is the current UTC month. Select `all` for all retained
history, optionally filter by task or integration ID, and group by task,
model or UTC day. Follow `nextOffset` to read additional groups. Model groups
include the integration ID to distinguish deployments with the same name.

Input and output totals include only reported tokens. Unknown token attempts
and unpriced attempts are counted separately. USD amounts are estimates from
the stored usage records. The totals cover retained records only, including
failed attempts when recorded. They are not an invoice or a budget limit.

Both tools are read-only and can be disabled in Copilot settings. Read-only
MCP clients can use the same tools. The reader loads the retained ledger from
the document store, so large installations should measure query cost before
using it at production scale.
