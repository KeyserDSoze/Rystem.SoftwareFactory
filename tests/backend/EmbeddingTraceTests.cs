using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;
using Xunit;

namespace Factory.Tests;

public sealed class EmbeddingTraceTests
{
    private sealed class Handler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(
                """{"data":[{"index":0,"embedding":[0.1,0.2]}],"usage":{"prompt_tokens":12}}""", Encoding.UTF8, "application/json") });
    }
    private sealed class Clients(HttpStatusCode status) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler(status));
    }
    private static AiRouter Router(MemoryDocumentStore store, HttpStatusCode status)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:key"] = "secret" }).Build();
        return new(new Clients(status), config, store, NullLogger<AiRouter>.Instance);
    }
    private static FactorySettings Settings() => FactorySettings.Default() with {
        Integrations = [new("embedding", "https://api.example.com", "chat", "key", EmbeddingModel: "vector",
            EmbeddingPricePerMillion: 1)], EmbeddingIntegrationId = "embedding"
    };

    [Fact]
    public async Task SuccessfulEmbeddingLinksUsageWithoutStoringInput()
    {
        var store = new MemoryDocumentStore();
        var vectors = await Router(store, HttpStatusCode.OK).Embed(Settings(), ["private input"], default);
        Assert.Equal([0.1, 0.2], vectors[0]);
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        var usage = Assert.Single(await store.List<AiUsage>("ai-usage", default)).Value;
        Assert.Equal("embedding", trace.Mode); Assert.Equal("succeeded", trace.Status);
        Assert.Equal(trace.Id, usage.RequestId); Assert.Equal(usage.Id, Assert.Single(trace.Attempts).UsageId);
        Assert.Equal("vector", usage.Model); Assert.Equal(12, usage.InputTokens);
        Assert.DoesNotContain("private", System.Text.Json.JsonSerializer.Serialize(trace));
    }

    [Fact]
    public async Task ProviderFailureIsRecorded()
    {
        var store = new MemoryDocumentStore();
        await Assert.ThrowsAsync<SemanticProviderException>(() =>
            Router(store, HttpStatusCode.TooManyRequests).Embed(Settings(), ["input"], default));
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal("failed", trace.Status);
        Assert.Equal("http-429", Assert.Single(trace.Attempts).Status);
    }

    [Fact]
    public async Task InvalidConfigurationIsTracedWithoutSending()
    {
        var store = new MemoryDocumentStore();
        await Assert.ThrowsAsync<DomainException>(() =>
            Router(store, HttpStatusCode.OK).Embed(Settings(), [], default));
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        var attempt = Assert.Single(trace.Attempts);
        Assert.Equal("configuration", attempt.Status); Assert.False(attempt.Sent); Assert.Null(attempt.UsageId);
        Assert.Empty(await store.List<AiUsage>("ai-usage", default));
    }

    [Fact]
    public async Task CancelledBatchDoesNotSend()
    {
        var store = new MemoryDocumentStore();
        using var ct = new CancellationTokenSource(); ct.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Router(store, HttpStatusCode.OK).Embed(Settings(), ["input"], ct.Token));
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal("cancelled", trace.Status); Assert.False(Assert.Single(trace.Attempts).Sent);
    }

}
