# Semantic context

In Settings, configure an integration with an embedding model and select it
under Semantic context. Azure uses the embedding deployment name and the
configured API version. The endpoint must use HTTPS and an allowed host.
Credentials remain on the API server.

In a project, build the index explicitly. The confirmation explains that
eligible file content is sent to the configured provider and may incur costs.
Search sends the query to the same provider. A query vector is cached for one
hour per project. Optional suite search includes up to 19 other projects in the
same suite, and only their current indexes. The API reports missing or stale
indexes. Rebuild after a project revision or embedding configuration change.

The index includes selected text files under src, tests, specs, docs, guides and
adr. Hidden paths and paths suggesting credentials or local settings are
excluded. These checks cannot identify every secret in source text. Review
project content before indexing. Each index is limited to 300 overlapping
chunks of up to 1,400 characters. A partial index is marked as truncated.

Enable **Use semantic search in AI tasks** to include retrieved project files in
workflow context and allow the Copilot semantic search tool. Local lexical
ranking remains available when the index or provider is unavailable. Budgeted
work runs use local context only to avoid unaccounted embedding requests.
Embeddings and their snippets are stored with project access controls. Provider
usage is recorded when reported, with optional embedding pricing in settings.
The index uses cosine similarity and does not search arbitrary repositories.

See [model token estimates](model-tokenizers.md) for embedding input limits.
