using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotAiRoutingTests
{
    private sealed class Router : IAiRouter, IToolAiRouter
    {
        public int Calls;
        public bool ProjectScope;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<AiToolReply> CompleteWithTools(FactorySettings settings, string task, AiChatMessage[] messages,
            AiToolDefinition[] tools, CancellationToken ct)
        {
            Calls++;
            if (ProjectScope)
            {
                Assert.DoesNotContain(tools, t => t.Name == "ai_routing");
                if (Calls == 1) return Task.FromResult(new AiToolReply(null, [new("call", "tools_of", """{"query":"routing"}""")]));
                if (Calls == 2) return Task.FromResult(new AiToolReply(null, [new("call", "ai_routing", "{}")]));
                Assert.Contains(messages, m => m.Role == "tool" && m.Content!.Contains("Tool unavailable"));
                return Task.FromResult(new AiToolReply("Done", []));
            }
            Assert.Contains(tools, t => t.Name == "ai_routing");
            return Task.FromResult(new AiToolReply("Done", []));
        }
    }

    private static async Task<(MemoryDocumentStore Store, FactoryService Factory, Copilot Copilot, Router Router)> Setup(int count = 2)
    {
        var store = new MemoryDocumentStore(); var router = new Router();
        var factory = new FactoryService(store, router, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with
        {
            Integrations = Enumerable.Range(0, count).Select(i => new AiIntegration("model-" + i,
                "https://private.example.com", "chat-" + i, "private-key", MaxRetries: 2, NativeTools: true,
                StreamingTools: true, EmbeddingModel: "vector-" + i)).ToArray(),
            Routes = new() { ["copilot"] = [new("model-0")], ["analysis"] = [new("model-0"), new("model-1")] },
            Roles = [new("analyst", "Analyze", "analysis", [new("model-1")])],
            EmbeddingIntegrationId = "model-0"
        }, settings.Revision, default);
        var queue = new VerificationQueue(store, factory);
        return (store, factory, new(store, factory, queue, new Autopilot(store, factory, queue), router), router);
    }

    private static JsonElement Args(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public async Task RoutingReaderReturnsOrderedTargetsAndSafeModelMetadata()
    {
        var (_, factory, copilot, _) = await Setup();
        var text = await copilot.ReadTool("ai_routing", null, Args("""{"task":"analysis"}"""), default);
        var data = Args(text);
        Assert.Equal((await factory.Settings(default)).Revision, data.GetProperty("revision").GetInt64());
        Assert.Equal(["model-0", "model-1"], data.GetProperty("routes").GetProperty("analysis")
            .EnumerateArray().Select(x => x.GetProperty("integrationId").GetString()));
        Assert.Equal("model-1", data.GetProperty("roleTargets")[0].GetProperty("targets")[0].GetProperty("integrationId").GetString());
        Assert.True(data.GetProperty("integrations")[0].GetProperty("streamingTools").GetBoolean());
        Assert.DoesNotContain("private", text); Assert.DoesNotContain("https://", text);
        Assert.DoesNotContain("secretId", text); Assert.DoesNotContain("baseUrl", text);
    }

    [Fact]
    public async Task IntegrationCatalogIsPagedAndValidatesFilters()
    {
        var (_, _, copilot, _) = await Setup(22);
        var first = Args(await copilot.ReadTool("ai_routing", null, Args("{}"), default));
        Assert.Equal(8, first.GetProperty("integrations").GetArrayLength());
        Assert.Equal(8, first.GetProperty("nextOffset").GetInt32());
        var last = Args(await copilot.ReadTool("ai_routing", null, Args("""{"offset":16}"""), default));
        Assert.Equal(6, last.GetProperty("integrations").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, last.GetProperty("nextOffset").ValueKind);
        foreach (var input in new[] { """{"task":"unknown"}""", """{"offset":-1}""", """{"offset":"1"}""",
            """{"integrationId":"missing"}""", """{"extra":true}""", """{"integrationId":"model-0","offset":1}""" })
            await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("ai_routing", null, Args(input), default));
        var selected = Args(await copilot.ReadTool("ai_routing", null, Args("""{"integrationId":"model-21"}"""), default));
        Assert.Equal("model-21", Assert.Single(selected.GetProperty("integrations").EnumerateArray()).GetProperty("id").GetString());
    }

    [Fact]
    public async Task ReaderIsScopedAndCanBeDisabled()
    {
        var (_, factory, copilot, router) = await Setup();
        await copilot.Turn(new("settings", null, null), null, "Explain routes", default);
        router.ProjectScope = true; router.Calls = 0;
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var session = await copilot.Turn(new("project", project.Value.Id, null), null, "Explain routing", default);
        Assert.DoesNotContain("ai_routing", session.Value.Messages.Last().Tools);
        var prefs = await copilot.Preferences(default);
        await copilot.SavePreferences(new(["ai_routing"]), prefs.Revision, default);
        await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("ai_routing", null, Args("{}"), default));
        Assert.DoesNotContain(await copilot.ReadTools(default), t => t.Id == "ai_routing");
    }

    private sealed class ProposalRouter : IAiRouter
    {
        private int calls;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            calls++;
            if (calls == 1) return Task.FromResult("""{"tool":"ai_routing","args":{"task":"analysis"}}""");
            Assert.Contains("model-1", input);
            return Task.FromResult("""{"tool":"propose_routes","args":{"routes":{"analysis":[{"integrationId":"model-1"}]}}}""");
        }
    }

    [Fact]
    public async Task RoutingProposalRequiresApprovalAndCanBeUndone()
    {
        var (store, factory, _, _) = await Setup();
        var ai = new ProposalRouter(); var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var original = await factory.Settings(default);
        var turn = await copilot.Turn(new("settings", null, null), null, "Change analysis routing", default);
        var id = turn.Value.Messages.Last().ProposalId!.Value;
        Assert.Equal(original.Revision, (await factory.Settings(default)).Revision);
        var applied = await copilot.DecideTeam(id, false, false, default);
        Assert.Equal("model-1", Assert.Single(applied.Value.Routes["analysis"]).IntegrationId);
        Assert.Equal(original.Value.Integrations, applied.Value.Integrations);
        var undone = await copilot.DecideTeam(id, true, false, default);
        Assert.Equal(original.Value.Routes["analysis"], undone.Value.Routes["analysis"]);
    }

    [Fact]
    public async Task McpAdvertisesOptionalRoutingFiltersAndReadsWithoutSecrets()
    {
        var (_, _, copilot, _) = await Setup();
        var gateway = new McpGateway(copilot);
        var list = await gateway.Handle(Args("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}"""), default);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(list.Body));
        var tool = doc.RootElement.GetProperty("result").GetProperty("tools").EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "ai_routing");
        Assert.Empty(tool.GetProperty("inputSchema").GetProperty("required").EnumerateArray());
        Assert.Equal("integer", tool.GetProperty("inputSchema").GetProperty("properties").GetProperty("offset").GetProperty("type").GetString());
        var result = await gateway.Handle(Args("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"ai_routing","arguments":{"task":"analysis"}}}"""), default);
        var json = JsonSerializer.Serialize(result.Body);
        Assert.Contains("model-1", json); Assert.DoesNotContain("private", json);
    }


    [Fact]
    public async Task EmptyCopilotRouteShowsAnalysisFallback()
    {
        var (_, factory, copilot, _) = await Setup();
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with { Routes = new() { ["analysis"] = [new("model-1")] } },
            settings.Revision, default);
        var data = Args(await copilot.ReadTool("ai_routing", null, Args("""{"task":"copilot"}"""), default));
        Assert.Empty(data.GetProperty("routes").GetProperty("copilot").EnumerateArray());
        Assert.Equal("model-1", data.GetProperty("effectiveRoutes").GetProperty("copilot")[0].GetProperty("integrationId").GetString());
    }

}
