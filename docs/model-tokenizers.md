# Model token estimates

In Settings, choose a chat tokenizer and an embedding tokenizer independently
for each integration. Automatic recognizes selected OpenAI model names.
For Azure deployment aliases or other custom names, select the encoding only
when it matches the deployed model. Otherwise leave Automatic to use the
fallback. The fallback uses a character heuristic for chat and UTF-8 bytes
for embeddings. No vocabulary is fetched at request time.

The router counts text using the selected local vocabulary. Chat message
framing and tool wrappers use estimated overhead. Provider templates can
differ, so a count is not a guaranteed context limit. The configured input
limit is checked for each target, including streaming and embeddings.
Cost-budgeted chat requests retain the conservative byte check and reserve
configured caps before dispatch.

Usage shows the estimate and its method. Calibration uses up to 20 successful
samples for the same integration, model and method, with at least three
samples required. The maximum ratio is bounded from 1 to 4. Older records
without a method are treated as character estimates. Reported provider tokens
remain the source for usage and cost reporting.

Implementation references
[Microsoft tokenization guide](https://learn.microsoft.com/en-us/dotnet/ai/how-to/use-tokenizers)
and [OpenAI tiktoken model mappings](https://github.com/openai/tiktoken/blob/main/tiktoken/model.py).
