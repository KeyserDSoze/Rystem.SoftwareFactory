# Local model token estimates

Use Microsoft.ML.Tokenizers with pinned, embedded cl100k_base and o200k_base
data packages. Reuse tokenizers and do not download vocabularies at runtime.
Resolve only known model names. Azure deployment aliases and other unknown
models use the existing fallback unless the operator chooses an encoding.

Chat framing and tool overhead remain estimates. Calibrate against successful
usage for the same integration, model and estimation method. Keep the
conservative byte-based reservation check for cost-budgeted requests.
Embedding models have an independent override and count each input separately.
