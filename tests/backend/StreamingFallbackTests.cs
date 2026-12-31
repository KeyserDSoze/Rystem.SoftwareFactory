using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;
using Xunit;

namespace Factory.Tests;

public sealed class StreamingFallbackTests
{
    private const string Success = """
        data: {"choices":[{"delta":{"content":"Hello"},"finish_reason":"stop"}]}

        data: {"choices":[],"usage":{"prompt_tokens":10,"completion_tokens":2}}

        data: [DONE]

        """;
    private sealed class Handler(params Func<HttpResponseMessage>[] responses) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(responses[Interlocked.Increment(ref Calls) - 1]());
        }
    }
    private sealed class Clients(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }
    private static HttpResponseMessage Stream(string text) => new(HttpStatusCode.OK) {
        Content = new StringContent(text, Encoding.UTF8, "text/event-stream") };
    private static AiRouter Router(MemoryDocumentStore store, Handler handler)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:key"] = "secret" }).Build();
        return new(new Clients(handler), config, store, NullLogger<AiRouter>.Instance);
    }
    private static FactorySettings Settings(int retries = 0) => FactorySettings.Default() with {
        Integrations = [new("primary", "https://api.example.com", "first", "key", MaxRetries: retries, NativeTools: true, StreamingTools: true),
            new("backup", "https://api.example.com", "second", "key", NativeTools: true, StreamingTools: true)],
        Routes = new() { ["copilot"] = [new("primary"), new("backup")] }
    };
    private static async Task<List<AiStreamPart>> Read(AiRouter router, FactorySettings settings, CancellationToken ct = default)
    {
        var parts = new List<AiStreamPart>();
        await foreach (var part in router.StreamWithTools(settings, "copilot", [new("user", "input")], [], ct)) parts.Add(part);
        return parts;
    }

    [Fact]
    public async Task RetriesBeforeOutputAndLinksAttempts()
    {
        var store = new MemoryDocumentStore();
        using var handler = new Handler(() => new(HttpStatusCode.TooManyRequests), () => Stream(Success));
        var parts = await Read(Router(store, handler), Settings(1));
        Assert.Equal("Hello", string.Concat(parts.Select(p => p.Text)));
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal("succeeded", trace.Status);
        Assert.Equal(["http-429", "succeeded"], trace.Attempts.Select(a => a.Status));
        Assert.Equal([0, 1], trace.Attempts.Select(a => a.AttemptIndex));
        Assert.True(trace.Attempts[0].RetryScheduled);
        var usage = (await store.List<AiUsage>("ai-usage", default)).Select(x => x.Value).ToArray();
        Assert.Equal(2, usage.Length); Assert.All(usage, u => Assert.Equal(trace.Id, u.RequestId));
    }

    [Fact]
    public async Task FallsBackBeforeAnyOutput()
    {
        var store = new MemoryDocumentStore();
        using var handler = new Handler(() => new(HttpStatusCode.ServiceUnavailable), () => Stream(Success));
        await Read(Router(store, handler), Settings());
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal([0, 1], trace.Attempts.Select(a => a.TargetIndex));
        Assert.Equal(["http-503", "succeeded"], trace.Attempts.Select(a => a.Status));
    }

    [Fact]
    public async Task NeverFallsBackAfterTextWasEmitted()
    {
        var store = new MemoryDocumentStore();
        using var handler = new Handler(() => Stream("data: {\"choices\":[{\"delta\":{\"content\":\"Partial\"}}]}\n\n"),
            () => Stream(Success));
        var parts = new List<AiStreamPart>();
        await Assert.ThrowsAsync<ExternalServiceException>(async () => {
            await foreach (var part in Router(store, handler).StreamWithTools(Settings(1), "copilot", [], [], default)) parts.Add(part);
        });
        Assert.Equal("Partial", string.Concat(parts.Select(p => p.Text)));
        Assert.Equal(1, handler.Calls);
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal("incomplete", trace.Status); Assert.Single(trace.Attempts);
        Assert.False(trace.Attempts[0].RetryScheduled);
    }

    [Fact]
    public async Task SkipsTargetsWithoutStreamingSupport()
    {
        var store = new MemoryDocumentStore();
        using var handler = new Handler(() => Stream(Success));
        var settings = Settings() with { Integrations = [
            new("primary", "https://api.example.com", "first", "key"),
            new("backup", "https://api.example.com", "second", "key", NativeTools: true, StreamingTools: true)] };
        await Read(Router(store, handler), settings);
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal(["unsupported-stream", "succeeded"], trace.Attempts.Select(a => a.Status));
        Assert.False(trace.Attempts[0].Sent); Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task CopilotEnablesStreamingWhenALaterTargetSupportsIt()
    {
        var store = new MemoryDocumentStore();
        using var handler = new Handler(() => Stream(Success));
        var router = Router(store, handler);
        var factory = new FactoryService(store, router, null!);
        var initial = await factory.Settings(default);
        var settings = Settings() with { Integrations = [
            new("primary", "https://api.example.com", "first", "key"),
            new("backup", "https://api.example.com", "second", "key", NativeTools: true, StreamingTools: true)] };
        await factory.SaveSettings(settings, initial.Revision, default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), router);
        Assert.True(await copilot.CanStream(default));
    }

    [Fact]
    public async Task CancellationDoesNotTryAnotherTarget()
    {
        var store = new MemoryDocumentStore();
        using var handler = new Handler(() => throw new OperationCanceledException());
        using var ct = new CancellationTokenSource();
        ct.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Read(Router(store, handler), Settings(1), ct.Token));
        Assert.Equal(0, handler.Calls);
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal("cancelled", trace.Status);
    }


    [Fact]
    public async Task RetriesTransportFailureBeforeOutput()
    {
        var store = new MemoryDocumentStore();
        using var handler = new Handler(() => throw new HttpRequestException("offline"), () => Stream(Success));
        await Read(Router(store, handler), Settings(1));
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal(["provider-error", "succeeded"], trace.Attempts.Select(a => a.Status));
        Assert.True(trace.Attempts[0].RetryScheduled);
    }

    [Fact]
    public async Task PermanentHttpErrorMovesToNextTargetWithoutRetry()
    {
        var store = new MemoryDocumentStore();
        using var handler = new Handler(() => new(HttpStatusCode.Unauthorized), () => Stream(Success));
        await Read(Router(store, handler), Settings(2));
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal([0, 1], trace.Attempts.Select(a => a.TargetIndex));
        Assert.False(trace.Attempts[0].RetryScheduled);
    }

}
