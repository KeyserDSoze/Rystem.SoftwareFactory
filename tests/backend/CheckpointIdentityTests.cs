using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class CheckpointIdentityTests
{
    private sealed class Router : IAiRouter
    {
        public int Calls { get; private set; }
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
            => Task.FromResult("reply-" + ++Calls);
    }

    private static FactorySettings Settings(string model) => FactorySettings.Default() with
    {
        Integrations = [new(model, "https://api.example.com", model, "key")],
        Routes = new() { ["analysis"] = [new(model)] },
        Roles = [new("analyst", "Analyze", "analysis")],
        Squads = [new("team", "analysis", ["analyst"])]
    };

    [Fact]
    public async Task SameRequestSurvivesRouteChangeButDifferentInputsAndRevisionsDoNot()
    {
        var store = new MemoryDocumentStore(); var ai = new Router();
        var run = new SquadExecution(store, ai); var id = Guid.NewGuid();
        Assert.Equal("reply-1", await run.Run(Settings("a"), "analysis", "Analyze", "input", id, 1, default));
        Assert.Equal("reply-1", await run.Run(Settings("b"), "analysis", "Analyze", "input", id, 1, default));
        Assert.Equal("reply-2", await run.Run(Settings("b"), "analysis", "Analyze", "changed", id, 1, default));
        Assert.Equal("reply-3", await run.Run(Settings("b"), "analysis", "Changed", "input", id, 1, default));
        Assert.Equal("reply-4", await run.Run(Settings("b"), "analysis", "Analyze", "input", id, 2, default));
        Assert.Equal("reply-5", await run.Run(Settings("b"), "analysis", "Analyze", "input", Guid.NewGuid(), 1, default));
        Assert.Equal(5, ai.Calls);
    }

    [Fact]
    public async Task LegacyCheckpointCanBeDiscoveredAndReusedAfterRoutingChanges()
    {
        var store = new MemoryDocumentStore(); var ai = new Router(); var id = Guid.NewGuid();
        var settings = Settings("a"); var role = settings.Roles[0]; int round = 1; long revision = 1;
        string task = "analysis", input = "input", instruction = "Analyze";
        var routed = settings;
        var prompt = instruction + "\nRole: " + role.Instructions + "\nUse output language: " + settings.Language + ". Keep JSON keys unchanged.";
        var legacy = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new { projectId = id, revision, task, role.Id, round, routed, prompt, input }))));
        await store.Save("ai-checkpoint", legacy, new AiCheckpoint(id, revision, task, role.Id, round, DateTimeOffset.UtcNow, "legacy"), 0, default);
        var run = new SquadExecution(store, ai);
        Assert.Equal("legacy", await run.Run(settings, task, instruction, input, id, revision, default));
        Assert.Equal("legacy", await run.Run(Settings("b"), task, instruction, input, id, revision, default));
        Assert.Equal(0, ai.Calls);
        Assert.Single(await run.History(id, default));
    }
}
