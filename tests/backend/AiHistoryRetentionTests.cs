using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class AiHistoryRetentionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    private static async Task<(MemoryDocumentStore Store, AiHistoryRetention Retention, AiRequestTrace Old,
        AiRequestTrace Running, AiUsage Usage)> Setup()
    {
        var store = new MemoryDocumentStore();
        var old = new AiRequestTrace(Guid.NewGuid(), "analysis", "text", Now.AddDays(-100), Now.AddDays(-99), "succeeded", []);
        var running = new AiRequestTrace(Guid.NewGuid(), "analysis", "text", Now.AddDays(-100), null, "running", []);
        var usage = new AiUsage(Guid.NewGuid(), "analysis", "model", "model", "succeeded", Now.AddDays(-100), 3, 10, 10, 2, null);
        var recent = old with { Id = Guid.NewGuid(), FinishedAt = Now.AddDays(-1) };
        var interrupted = old with { Id = Guid.NewGuid(), Status = "interrupted", FinishedAt = null, RecoveredAt = Now.AddDays(-95) };
        var legacy = old with { Id = Guid.NewGuid(), Status = "failed", FinishedAt = null };
        foreach (var t in new[] { old, running, recent, interrupted, legacy })
            await store.Save("ai-request-trace", t.Id.ToString(), t, 0, default);
        await store.Save("ai-usage", usage.Id.ToString(), usage, 0, default);
        return (store, new(store), old, running, usage);
    }

    [Fact]
    public async Task PreviewExcludesActiveRecentAndUnclassifiedTraces()
    {
        var (_, retention, old, running, usage) = await Setup();
        var preview = await retention.Preview(90, Now, default);
        Assert.Equal(3, preview.Candidates.Length);
        Assert.Contains(preview.Candidates, x => x.Id == old.Id);
        Assert.Contains(preview.Candidates, x => x.Id == usage.Id);
        Assert.DoesNotContain(preview.Candidates, x => x.Id == running.Id);
        await Assert.ThrowsAsync<DomainException>(() => retention.Preview(29, Now, default));
    }

    [Fact]
    public async Task PurgeRequiresConfirmationAndRecordsAnAtomicReceipt()
    {
        var (store, retention, old, running, usage) = await Setup();
        var selections = new[] { new AiHistorySelection("trace", old.Id, 1), new AiHistorySelection("usage", usage.Id, 1) };
        await Assert.ThrowsAsync<DomainException>(() => retention.Purge(90, selections, "", Now, default));
        var receipt = await retention.Purge(90, selections, AiHistoryRetention.Confirmation, Now, default);
        Assert.Null(await store.Get<AiRequestTrace>("ai-request-trace", old.Id.ToString(), default));
        Assert.Null(await store.Get<AiUsage>("ai-usage", usage.Id.ToString(), default));
        Assert.NotNull(await store.Get<AiRequestTrace>("ai-request-trace", running.Id.ToString(), default));
        Assert.NotNull(await store.Get<AiHistoryPurgeReceipt>("ai-history-purge", receipt.Id.ToString(), default));
    }

    [Fact]
    public async Task StaleOrIneligibleSelectionRollsBackTheWholeBatch()
    {
        var (store, retention, old, running, usage) = await Setup();
        await Assert.ThrowsAsync<ConcurrencyException>(() => retention.Purge(90,
            [new("trace", old.Id, 1), new("usage", usage.Id, 2)], AiHistoryRetention.Confirmation, Now, default));
        await Assert.ThrowsAsync<DomainException>(() => retention.Purge(90,
            [new("trace", old.Id, 1), new("trace", running.Id, 1)], AiHistoryRetention.Confirmation, Now, default));
        Assert.NotNull(await store.Get<AiRequestTrace>("ai-request-trace", old.Id.ToString(), default));
        Assert.Empty(await store.List<AiHistoryPurgeReceipt>("ai-history-purge", default));
        await Assert.ThrowsAsync<DomainException>(() => retention.Purge(90,
            [new("project", old.Id, 1)], AiHistoryRetention.Confirmation, Now, default));
    }

    [Fact]
    public async Task UsageForRunningRequestsAndUnknownStatusesArePreserved()
    {
        var (store, retention, _, running, usage) = await Setup();
        var linked = usage with { Id = Guid.NewGuid(), RequestId = running.Id };
        var unknown = usage with { Id = Guid.NewGuid(), Status = "running" };
        foreach (var u in new[] { linked, unknown }) await store.Save("ai-usage", u.Id.ToString(), u, 0, default);
        var preview = await retention.Preview(90, Now, default);
        Assert.DoesNotContain(preview.Candidates, c => c.Id == linked.Id || c.Id == unknown.Id);
        await Assert.ThrowsAsync<DomainException>(() => retention.Purge(90,
            [new("usage", linked.Id, 1)], AiHistoryRetention.Confirmation, Now, default));
        await Assert.ThrowsAsync<DomainException>(() => retention.Purge(90,
            [new("usage", unknown.Id, 1)], AiHistoryRetention.Confirmation, Now, default));
    }
}
