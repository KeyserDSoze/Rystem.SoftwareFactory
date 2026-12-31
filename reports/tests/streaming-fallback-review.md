# Streaming fallback review

The xUnit suite exercises retry, fallback, unsupported targets, cancellation,
Copilot availability and failure after partial output. HTTP responses are
simulated. The request trace records the ordered attempts and usage IDs.

No replay occurs after the caller receives output. Provider charges can occur
for unsuccessful attempts. Live provider compatibility remains to be verified.

Embedding trace tests cover successful and failed provider calls. Embeddings use
one configured integration and do not retry. See ADR 035.
