# Model token estimates

Use a local tokenizer for supported model vocabularies and expose explicit
encoding overrides for custom deployments.

## Acceptance

- Resolve known OpenAI model names to cl100k_base or o200k_base.
- Require an explicit encoding for Azure deployment aliases and unknown models.
  Retain the previous heuristic when no encoding is selected.
- Count chat content and tool schemas with an estimated framing overhead.
  Count embedding inputs separately using the selected vocabulary.
- Apply estimates to text, tool, streaming and embedding input limits.
- Record the estimation method and calibrate only against matching history.
- Keep conservative cost-budget reservations and provider-reported usage separate.
