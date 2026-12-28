using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using Xunit;

namespace Factory.Tests;

public sealed class AiCapabilityTests
{
    private sealed class Handler : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("""{"id":"model","context_window":32000,"max_output_tokens":4000}""") });
        }
    }
    private sealed class Clients(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    [Fact]
    public async Task MetadataProbeDoesNotMakeAChatRequest()
    {
        var store = new MemoryDocumentStore(); var handler = new Handler(); var clients = new Clients(handler);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:key"] = "secret" }).Build();
        var router = new AiRouter(clients, config, store, NullLogger<AiRouter>.Instance);
        var probe = new AiCapabilityProbe(clients, config, router, store);
        var settings = FactorySettings.Default() with { Integrations = [new("id", "https://api.example.com", "model", "key")] };
        var snapshot = await probe.Probe(settings, "id", false, default);
        Assert.Equal(32000, snapshot.ContextTokens); Assert.Equal(4000, snapshot.OutputTokens);
        Assert.Equal("untested", snapshot.Tools); Assert.Equal(1, handler.Calls);
        Assert.Single(await store.List<AiCapabilitySnapshot>("ai-capabilities", default));
    }

    [Fact]
    public void EstimatesUseOnlyMatchingSuccessfulModelHistory()
    {
        AiUsage Sample(string model, int actual) => new(Guid.NewGuid(), "analysis", "id", model, "succeeded",
            DateTimeOffset.UtcNow, 10, 100, actual, 1, null);
        var history = new[] { Sample("model", 150), Sample("model", 180), Sample("model", 160), Sample("other", 400) };
        Assert.Equal(180, AiTokenEstimate.Calibrate(100, history, "id", "model"));
        Assert.Equal(100, AiTokenEstimate.Calibrate(100, history, "id", "other"));
    }
}
