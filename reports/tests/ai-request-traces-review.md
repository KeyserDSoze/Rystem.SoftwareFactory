# AI request traces review

Backend tests cover request identity across retries, simultaneous requests,
missing routes, skipped tool targets, fallback and streaming usage linkage.
The browser test expands a trace and verifies the ordered attempts. Guide
captures use simulated trace data in English and Italian.

The router records metadata without prompts, responses or credentials.
Trace persistence is best effort. Streaming has no retry or fallback and
embedding requests are outside this trace contract. Real provider behavior
requires configured credentials and separate verification.
