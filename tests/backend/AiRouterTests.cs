using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;
using Xunit;

namespace Factory.Tests;

public sealed class AiRouterTests
{
    private sealed class Handler : HttpMessageHandler
    {
        public int Calls;
        public int Failures;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            if (Calls <= Failures) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"choices":[{"message":{"content":"done"}}],"usage":{"prompt_tokens":100,"completion_tokens":50}}""", Encoding.UTF8, "application/json")
            });
        }
    }
    private sealed class Clients(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    [Fact]
    public async Task RouterSkipsOversizedTargetsAndRecordsReportedUsageWithoutSecrets()
    {
        var store = new MemoryDocumentStore(); var handler = new Handler();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:secret"] = "private-value"
        }).Build();
        var router = new AiRouter(new Clients(handler), config, store, NullLogger<AiRouter>.Instance);
        var settings = FactorySettings.Default() with
        {
            Integrations = [new("small", "https://api.example.com", "small", "secret", MaxInputTokens: 1),
                new("large", "https://api.example.com", "large", "secret", InputPricePerMillion: 2, OutputPricePerMillion: 4)],
            Routes = new() { ["analysis"] = [new("small"), new("large")] }
        };
        settings.Validate();
        Assert.Equal("done", await router.Complete(settings, "analysis", "instruction", "input text", CancellationToken.None));
        Assert.Equal(1, handler.Calls);
        var usage = (await store.List<AiUsage>("ai-usage", CancellationToken.None)).Select(x => x.Value).ToArray();
        Assert.Contains(usage, x => x.Status == "context-limit");
        var success = Assert.Single(usage, x => x.Status == "succeeded");
        Assert.Equal(100, success.InputTokens); Assert.Equal(50, success.OutputTokens);
        Assert.Equal(0.0004, success.EstimatedCostUsd!.Value, 8);
        Assert.DoesNotContain("private-value", System.Text.Json.JsonSerializer.Serialize(usage));
    }
    [Fact]
    public async Task TransientFailuresRetryWithinTheConfiguredTarget()
    {
        var store = new MemoryDocumentStore(); var handler = new Handler { Failures = 1 };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:secret"] = "private-value"
        }).Build();
        var router = new AiRouter(new Clients(handler), config, store, NullLogger<AiRouter>.Instance);
        var settings = FactorySettings.Default() with
        {
            Integrations = [new("primary", "https://api.example.com", "model", "secret", MaxRetries: 1)],
            Routes = new() { ["analysis"] = [new("primary")] }
        };
        settings.Validate();
        Assert.Equal("done", await router.Complete(settings, "analysis", "instruction", "input", default));
        Assert.Equal(2, handler.Calls);
        var attempts = (await store.List<AiUsage>("ai-usage", default)).Select(x => x.Value.Status);
        Assert.Contains("http-429", attempts);
        Assert.Contains("succeeded", attempts);
    }

}
