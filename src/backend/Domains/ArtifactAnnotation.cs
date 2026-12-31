using System.Security.Cryptography;
using System.Text;

namespace Factory.Domains;

public sealed record AnnotationAnchor(string Path, int Start, string Quote, string ContentHash)
{
    public static string Hash(string content) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();

    public static AnnotationAnchor Create(Artifact artifact, int start, string quote)
    {
        if (quote is null || quote.Length is < 1 or > 2000 || start < 0 ||
            start > artifact.Content.Length - quote.Length ||
            !artifact.Content.AsSpan(start, quote.Length).SequenceEqual(quote.AsSpan()) ||
            SplitsPair(artifact.Content, start) || SplitsPair(artifact.Content, start + quote.Length))
            throw new DomainException("Select an exact text range of at most 2000 characters.");
        return new(artifact.Path, start, quote, Hash(artifact.Content));
    }

    private static bool SplitsPair(string text, int offset) =>
        offset > 0 && offset < text.Length && char.IsHighSurrogate(text[offset - 1]) && char.IsLowSurrogate(text[offset]);
}

public sealed record AnnotationMessage(string Author, string Body, DateTimeOffset At)
{
    public static AnnotationMessage Create(string author, string body)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Length > 4000)
            throw new DomainException("An annotation message must contain 1 to 4000 characters.");
        return new(author, body.Trim(), DateTimeOffset.UtcNow);
    }
}

public sealed record AnnotationThread(Guid Id, Guid ProjectId, AnnotationAnchor Anchor, AnnotationMessage[] Messages,
    string Status = "open", bool Withdrawn = false, bool Outdated = false, string Tag = "general")
{
    public bool Resolved => Status is "handled" or "dismissed";
    public static string NormalizeTag(string? tag)
    {
        if (tag is null) return "general";
        tag = tag.Trim();
        if (tag.Length is < 1 or > 64 || tag.Any(char.IsControl))
            throw new DomainException("A tag must contain 1 to 64 characters.");
        return tag;
    }
    public static void ValidateStatus(string status)
    {
        if (status is not ("open" or "later" or "handled" or "dismissed"))
            throw new DomainException("Unknown annotation status.");
    }
}

public sealed record AnnotationStatusChange(Guid Id, long Revision, string Status);
public sealed record AnnotationFilter(string? Path, string? Status, string? Tag, int Offset = 0);
