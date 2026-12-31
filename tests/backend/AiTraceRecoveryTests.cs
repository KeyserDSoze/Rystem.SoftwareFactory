using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using Xunit;

namespace Factory.Tests;

public sealed class AiTraceRecoveryTests
{
    private sealed class BlockingHandler : HttpMessageHandler
    {
        public readonly TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Entered.TrySetResult();
            await Release.Task.WaitAsync(ct);
            return new(HttpStatusCode.OK) { Content = new StringContent("""{"choices":[{"message":{"content":"done"}}]}""") };
        }
    }
    private sealed class Clients(BlockingHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    private sealed class RenewOnRecovery(MemoryDocumentStore inner, DateTimeOffset now) : IDocumentStore
    {
        public Task<Stored<T>?> Get<T>(string kind, string id, CancellationToken ct) => inner.Get<T>(kind, id, ct);
        public Task<Stored<T>[]> List<T>(string kind, CancellationToken ct) => inner.List<T>(kind, ct);
        public async Task<long> Save<T>(string kind, string id, T value, long revision, CancellationToken ct)
        {
            if (value is AiRequestTrace { Status: "interrupted" })
            {
                var current = (await inner.Get<AiRequestTrace>(kind, id, ct))!;
                await inner.Save(kind, id, current.Value with { LeaseExpiresAt = now.AddMinutes(2) }, current.Revision, ct);
            }
            return await inner.Save(kind, id, value, revision, ct);
        }
        public Task SaveMany<T>(string kind, DocumentUpdate<T>[] updates, CancellationToken ct) => inner.SaveMany(kind, updates, ct);
    }

    [Fact]
    public async Task AConcurrentRenewalWinsAgainstRecovery()
    {
        var store = new MemoryDocumentStore(); var now = DateTimeOffset.UtcNow;
        var trace = new AiRequestTrace(Guid.NewGuid(), "analysis", "text", now.AddMinutes(-5), null, "running", [],
            now.AddMinutes(-4), now.AddMinutes(-2));
        await store.Save("ai-request-trace", trace.Id.ToString(), trace, 0, default);
        Assert.Equal(0, await AiTraceRecovery.Recover(new RenewOnRecovery(store, now), now, default));
        var renewed = (await store.Get<AiRequestTrace>("ai-request-trace", trace.Id.ToString(), default))!.Value;
        Assert.Equal("running", renewed.Status);
        Assert.True(renewed.LeaseExpiresAt > now);
    }

    [Fact]
    public async Task OnlyExpiredLeasesAreRecoveredAndConcurrentWorkersHaveOneWinner()
    {
        var store = new MemoryDocumentStore(); var now = DateTimeOffset.UtcNow;
        var pending = new AiPendingAttempt(Guid.NewGuid(), 1, 2, "primary", "model", "provider", now.AddMinutes(-4));
        var expired = new AiRequestTrace(Guid.NewGuid(), "analysis", "text", now.AddMinutes(-5), null, "running", [],
            now.AddMinutes(-4), now.AddMinutes(-2), pending);
        var live = expired with { Id = Guid.NewGuid(), LeaseExpiresAt = now.AddSeconds(5) };
        var legacy = expired with { Id = Guid.NewGuid(), LastHeartbeatAt = null, LeaseExpiresAt = null };
        var done = expired with { Id = Guid.NewGuid(), Status = "succeeded", FinishedAt = now.AddMinutes(-3) };
        var grace = expired with { Id = Guid.NewGuid(), LeaseExpiresAt = now.AddSeconds(-20) };
        foreach (var t in new[] { expired, live, legacy, done, grace })
            await store.Save("ai-request-trace", t.Id.ToString(), t, 0, default);
        var counts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => AiTraceRecovery.Recover(store, now, default))));
        Assert.Equal(1, counts.Sum());
        var recovered = (await store.Get<AiRequestTrace>("ai-request-trace", expired.Id.ToString(), default))!.Value;
        Assert.Equal("interrupted", recovered.Status);
        Assert.Equal(now, recovered.RecoveredAt);
        Assert.Null(recovered.FinishedAt);
        Assert.Null(recovered.LeaseExpiresAt);
        Assert.Equal(pending, recovered.PendingAttempt);
        foreach (var t in new[] { live, legacy, done, grace })
            Assert.Equal(t.Status, (await store.Get<AiRequestTrace>("ai-request-trace", t.Id.ToString(), default))!.Value.Status);
        Assert.Equal(0, await AiTraceRecovery.Recover(store, now, default));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DispatchIsPersistedAndARecoveredTraceCannotBeOverwritten(bool recover)
    {
        var store = new MemoryDocumentStore(); using var handler = new BlockingHandler();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:key"] = "private-secret" }).Build();
        var router = new AiRouter(new Clients(handler), config, store, NullLogger<AiRouter>.Instance);
        var settings = FactorySettings.Default() with {
            Integrations = [new("primary", "https://api.example.com", "model", "key")],
            Routes = new() { ["analysis"] = [new("primary")] }
        };
        var request = router.CompleteWithProvenance(settings, "analysis", "private prompt", "private input", default);
        try
        {
            await handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var running = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
            Assert.Equal("running", running.Status);
            Assert.NotNull(running.PendingAttempt);
            Assert.True(running.LeaseExpiresAt > DateTimeOffset.UtcNow);
            Assert.Equal(0, await AiTraceRecovery.Recover(store, DateTimeOffset.UtcNow, default));
            if (recover)
                Assert.Equal(1, await AiTraceRecovery.Recover(store, DateTimeOffset.UtcNow.AddMinutes(3), default));
            var json = System.Text.Json.JsonSerializer.Serialize(running);
            Assert.DoesNotContain("private", json);
            Assert.DoesNotContain("api.example.com", json);
        }
        finally { handler.Release.TrySetResult(); }
        await request;
        var finished = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal(recover ? "interrupted" : "succeeded", finished.Status);
        if (recover) Assert.NotNull(finished.PendingAttempt);
        else Assert.Null(finished.PendingAttempt);
        Assert.Null(finished.LeaseExpiresAt);
        Assert.NotNull(finished.LastHeartbeatAt);
        Assert.Equal(recover ? 0 : 1, finished.Attempts.Length);
    }
}
