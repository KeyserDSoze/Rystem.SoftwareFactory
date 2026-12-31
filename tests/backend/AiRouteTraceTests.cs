using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;
using Xunit;

namespace Factory.Tests;

public sealed class AiRouteTraceTests
{
    private sealed class Handler : HttpMessageHandler
    {
        private int calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (Interlocked.Increment(ref calls) == 1) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent("""{"choices":[{"message":{"content":"done"}}]}""", Encoding.UTF8, "application/json") });
        }
    }
    private sealed class Clients(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }
    private static AiRouter Router(MemoryDocumentStore store, Handler handler)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:key"] = "private-secret" }).Build();
        return new(new Clients(handler), config, store, NullLogger<AiRouter>.Instance);
    }
    private static FactorySettings Settings() => FactorySettings.Default() with {
        Integrations = [new("primary", "https://api.example.com", "model", "key", MaxRetries: 1)],
        Routes = new() { ["analysis"] = [new("primary")] }
    };

    [Fact]
    public async Task RetriesHaveOneRequestAndDistinctLinkedAttempts()
    {
        var store = new MemoryDocumentStore(); var router = Router(store, new());
        var result = await router.CompleteWithProvenance(Settings(), "analysis", "private prompt", "private input", default);
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal(result.Source.RequestId, trace.Id);
        Assert.Equal("succeeded", trace.Status);
        Assert.Equal([0, 1], trace.Attempts.Select(a => a.AttemptIndex));
        Assert.Equal(["http-429", "succeeded"], trace.Attempts.Select(a => a.Status));
        Assert.True(trace.Attempts[0].RetryScheduled);
        Assert.Equal(result.Source.UsageId, trace.Attempts[1].UsageId);
        Assert.All((await store.List<AiUsage>("ai-usage", default)).Select(x => x.Value), u => Assert.Equal(trace.Id, u.RequestId));
        var json = System.Text.Json.JsonSerializer.Serialize(trace);
        Assert.DoesNotContain("private", json);
        Assert.DoesNotContain("api.example.com", json);
    }

    [Fact]
    public async Task ConcurrentRequestsHaveSeparateOccurrences()
    {
        var store = new MemoryDocumentStore(); var router = Router(store, new());
        var results = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => router.CompleteWithProvenance(Settings(), "analysis", "instruction", "same input", default)));
        Assert.Equal(4, results.Select(r => r.Source.RequestId).Distinct().Count());
        Assert.Equal(4, (await store.List<AiRequestTrace>("ai-request-trace", default)).Length);
    }

    [Fact]
    public async Task MissingRouteFinishesAsFailedWithoutSending()
    {
        var store = new MemoryDocumentStore(); var router = Router(store, new());
        await Assert.ThrowsAsync<DomainException>(() =>
            router.CompleteWithProvenance(Settings(), "missing", "instruction", "input", default));
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal("failed", trace.Status); Assert.NotNull(trace.FinishedAt);
        Assert.Empty(trace.Attempts);
        Assert.Empty(await store.List<AiUsage>("ai-usage", default));
    }

    [Fact]
    public async Task UnsupportedToolTargetIsVisibleBeforeFallback()
    {
        var store = new MemoryDocumentStore(); var router = Router(store, new());
        var settings = Settings() with {
            Integrations = [new("primary", "https://api.example.com", "first", "key"),
                new("secondary", "https://api.example.com", "second", "key", MaxRetries: 1, NativeTools: true)],
            Routes = new() { ["analysis"] = [new("primary"), new("secondary")] }
        };
        await router.CompleteWithTools(settings, "analysis", [new("user", "input")], [], default);
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal("succeeded", trace.Status); Assert.Equal("tools", trace.Mode);
        Assert.Equal([0, 1, 1], trace.Attempts.Select(a => a.TargetIndex));
        Assert.Equal(["unsupported-tools", "http-429", "succeeded"], trace.Attempts.Select(a => a.Status));
        Assert.False(trace.Attempts[0].Sent); Assert.Null(trace.Attempts[0].UsageId);
    }

}
