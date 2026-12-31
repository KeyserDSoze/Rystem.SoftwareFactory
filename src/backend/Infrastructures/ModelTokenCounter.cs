using Factory.Business;
using Factory.Domains;
using Microsoft.ML.Tokenizers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Factory.Infrastructures;

public sealed record ModelTokenEstimate(int Tokens, string Method);

public static class ModelTokenCounter
{
    // Vocabularies are embedded in the pinned data packages. Reuse the
    // tokenizers and never download vocabulary files at runtime.
    private static readonly Lazy<Tokenizer> Cl100k = new(() => TiktokenTokenizer.CreateForEncoding("cl100k_base"));
    private static readonly Lazy<Tokenizer> O200k = new(() => TiktokenTokenizer.CreateForEncoding("o200k_base"));

    public static string Resolve(AiIntegration integration, bool embedding)
    {
        var configured = embedding ? integration.EmbeddingTokenizerEncoding : integration.TokenizerEncoding;
        if (configured is not null)
        {
            if (!AiIntegration.ValidEncoding(configured)) throw new DomainException("Invalid tokenizer encoding.");
            return configured;
        }
        // Azure model names can be arbitrary deployment aliases.
        if (integration.Provider == "azure-openai") return "characters";
        var model = (embedding ? integration.EmbeddingModel : integration.Model)?.ToLowerInvariant() ?? "";
        if (embedding)
            return model is "text-embedding-ada-002" or "text-embedding-3-small" or "text-embedding-3-large"
                ? "cl100k_base" : "characters";
        if (Regex.IsMatch(model, @"^(gpt-4o|gpt-4\.1|gpt-4\.5|gpt-5(?:\.\d+)?|chatgpt-4o|o1|o3|o4-mini)(-|$)", RegexOptions.CultureInvariant))
            return "o200k_base";
        if (Regex.IsMatch(model, @"^(gpt-4|gpt-3\.5-turbo|gpt-35-turbo)(-|$)", RegexOptions.CultureInvariant))
            return "cl100k_base";
        return "characters";
    }

    public static int CountText(string text, string encoding) => encoding switch
    {
        "cl100k_base" => Cl100k.Value.CountTokens(text),
        "o200k_base" => O200k.Value.CountTokens(text),
        _ => throw new DomainException("A supported tokenizer encoding is required.")
    };

    public static ModelTokenEstimate Chat(AiIntegration integration, AiChatMessage[] messages, AiToolDefinition[]? tools)
    {
        var encoding = Resolve(integration, false);
        if (encoding == "characters")
        {
            int chars = JsonSerializer.Serialize(messages).Length + (tools is null ? 0 : JsonSerializer.Serialize(tools).Length);
            return new(Math.Max(1, (chars + 3) / 4), "characters");
        }
        // Text is tokenized with the selected vocabulary. Message framing and
        // tool wrappers are estimates because providers can change templates.
        long count = 3;
        foreach (var m in messages)
        {
            count += 3 + CountText(m.Role, encoding);
            if (m.Content is not null) count += CountText(m.Content, encoding);
            if (m.ToolCallId is not null) count += CountText(m.ToolCallId, encoding) + 1;
            foreach (var call in m.ToolCalls ?? [])
                count += 4 + CountText(call.Id, encoding) + CountText(call.Name, encoding) + CountText(call.Arguments, encoding);
        }
        foreach (var tool in tools ?? [])
            count += 8 + CountText(tool.Name, encoding) + CountText(tool.Description, encoding) + CountText(tool.Parameters.GetRawText(), encoding);
        return new((int)Math.Min(int.MaxValue, Math.Max(1, count)), encoding);
    }

    public static ModelTokenEstimate Embedding(AiIntegration integration, string[] texts)
    {
        var encoding = Resolve(integration, true);
        if (encoding == "characters")
            return new(Math.Max(1, Encoding.UTF8.GetByteCount(string.Join("\n", texts))), "utf8-bytes");
        long count = texts.Sum(t => (long)CountText(t, encoding));
        return new((int)Math.Min(int.MaxValue, Math.Max(1, count)), encoding);
    }
}
