using Factory.Domains;

namespace Factory.Business;

public sealed record AiHistoryCandidate(string Kind, Guid Id, long Revision, DateTimeOffset At, string Status);
public sealed record AiHistorySelection(string Kind, Guid Id, long Revision);
public sealed record AiHistoryPreview(int Days, DateTimeOffset Cutoff, AiHistoryCandidate[] Candidates);
public sealed record AiHistoryPurgeReceipt(Guid Id, DateTimeOffset At, DateTimeOffset Cutoff, AiHistorySelection[] Deleted);

// Implementations must recheck eligibility and revisions and save the receipt atomically with deletion.
public interface IAiHistoryStore
{
    Task<AiHistoryCandidate[]> AiHistoryCandidates(DateTimeOffset cutoff, int limit, CancellationToken ct);
    Task PurgeAiHistory(AiHistoryPurgeReceipt receipt, CancellationToken ct);
}

public sealed class AiHistoryRetention(IDocumentStore store)
{
    public const string Confirmation = "DELETE AI HISTORY";
    public const int BatchLimit = 100;
    public static AiHistoryCandidate? Candidate(Stored<AiRequestTrace> item)
    {
        var t = item.Value;
        if (t.Status is not ("succeeded" or "failed" or "cancelled" or "incomplete" or "interrupted")) return null;
        var completed = t.FinishedAt ?? (t.Status == "interrupted" ? t.RecoveredAt : null);
        return completed is null || completed == default(DateTimeOffset) ? null :
            new("trace", t.Id, item.Revision, completed.Value, t.Status);
    }
    public static AiHistoryCandidate? Candidate(Stored<AiUsage> item)
    {
        var u = item.Value;
        bool http = u.Status is { Length: 8 } && u.Status.StartsWith("http-", StringComparison.Ordinal) &&
            u.Status.AsSpan(5).ToString().All(char.IsAsciiDigit);
        if (u.At == default || !http && u.Status is not ("succeeded" or "failed" or "cancelled" or "incomplete" or "provider-error" or
            "invalid-response" or "configuration" or "context-limit" or "budget-configuration" or "budget-limit")) return null;
        return new("usage", u.Id, item.Revision, u.At, u.Status);
    }

    private static DateTimeOffset Cutoff(int days, DateTimeOffset now)
    {
        if (days is < 30 or > 3650) throw new DomainException("Retention must be between 30 and 3650 days.");
        return now.ToUniversalTime().AddDays(-days);
    }
    private IAiHistoryStore History => store as IAiHistoryStore ??
        throw new DomainException("AI history retention is unavailable for this store.");

    public async Task<AiHistoryPreview> Preview(int days, DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = Cutoff(days, now);
        return new(days, cutoff, await History.AiHistoryCandidates(cutoff, BatchLimit, ct));
    }

    public async Task<AiHistoryPurgeReceipt> Purge(int days, AiHistorySelection[]? selections, string? confirmation,
        DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = Cutoff(days, now);
        if (confirmation != Confirmation) throw new DomainException("Explicit deletion confirmation is required.");
        if (selections is null || selections.Length is < 1 or > BatchLimit ||
            selections.Any(s => s is null || s.Kind is not ("trace" or "usage") || s.Id == Guid.Empty || s.Revision < 1) ||
            selections.Select(s => (s.Kind, s.Id)).Distinct().Count() != selections.Length)
            throw new DomainException("Select between one and 100 distinct history records.");
        var receipt = new AiHistoryPurgeReceipt(Guid.NewGuid(), now.ToUniversalTime(), cutoff, selections);
        await History.PurgeAiHistory(receipt, ct);
        return receipt;
    }
}
