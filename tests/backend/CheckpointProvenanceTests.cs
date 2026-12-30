using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class CheckpointProvenanceTests
{
    private sealed class Handler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content!.ReadAsStringAsync(ct).GetAwaiter().GetResult();
            if (body.Contains("first-model", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"choices":[{"message":{"content":"done"}}]}""", Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class Clients : IHttpClientFactory
    {
        private readonly Handler handler = new();
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    [Fact]
    public async Task CheckpointLinksSuccessfulFallbackUsageAndPreservesItOnReuse()
    {
        var store = new MemoryDocumentStore();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:secret"] = "private-value"
        }).Build();
        var router = new AiRouter(new Clients(), config, store, NullLogger<AiRouter>.Instance);
        var settings = FactorySettings.Default() with
        {
            Integrations = [new("first", "https://api.example.com", "first-model", "secret", MaxRetries: 0),
                new("fallback", "https://api.example.com", "second-model", "secret", MaxRetries: 0)],
            Routes = new() { ["analysis"] = [new("first"), new("fallback")] },
            Roles = [], Squads = []
        };
        var id = Guid.NewGuid(); var squad = new SquadExecution(store, router);
        Assert.Equal("done", await squad.Run(settings, "analysis", "Analyze", "input", id, 1, default));
        var checkpoint = Assert.Single(await squad.History(id, default));
        Assert.NotNull(checkpoint.Source);
        Assert.Equal("fallback", checkpoint.Source!.IntegrationId);
        Assert.Equal("second-model", checkpoint.Source.Model);
        Assert.Equal("openai-compatible", checkpoint.Source.Provider);
        var stored = Assert.Single(await store.List<AiCheckpoint>("ai-checkpoint", default)).Value;
        var json = JsonSerializer.Serialize(stored);
        Assert.DoesNotContain("private-value", json);
        Assert.DoesNotContain("api.example.com", json);
        var usage = (await store.List<AiUsage>("ai-usage", default)).Select(x => x.Value).ToArray();
        Assert.Equal("succeeded", Assert.Single(usage, x => x.Id == checkpoint.Source.UsageId).Status);
        Assert.Contains(usage, x => x.Status == "http-400");
        Assert.Equal("done", await squad.Run(settings with { Routes = new() { ["analysis"] = [new("first")] } },
            "analysis", "Analyze", "input", id, 1, default));
        Assert.Equal(checkpoint.Source, Assert.Single(await squad.History(id, default)).Source);
        Assert.Equal(2, (await store.List<AiUsage>("ai-usage", default)).Length);
    }

    [Fact]
    public async Task OldCheckpointsHaveUnknownSource()
    {
        var store = new MemoryDocumentStore(); var id = Guid.NewGuid();
        var legacy = JsonSerializer.Deserialize<AiCheckpoint>(JsonSerializer.Serialize(new
        {
            ProjectId = id, ProjectRevision = 1L, Task = "analysis", RoleId = "analyst",
            Round = 1, CompletedAt = DateTimeOffset.UtcNow, Output = "old output"
        }))!;
        await store.Save("ai-checkpoint", "old", legacy, 0, default);
        var squad = new SquadExecution(store, new AiRouter(new Clients(), new ConfigurationBuilder().Build(), store,
            NullLogger<AiRouter>.Instance));
        Assert.Null(Assert.Single(await squad.History(id, default)).Source);
    }
}
