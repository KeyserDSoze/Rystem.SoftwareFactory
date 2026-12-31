using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotSettingsInsightsTests
{
    private static JsonElement Json(string value) => JsonDocument.Parse(value).RootElement.Clone();

    private static async Task<(MemoryDocumentStore Store, FactoryService Factory, Copilot Copilot)> Setup()
    {
        var store = new MemoryDocumentStore();
        var factory = new FactoryService(store, null!, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with
        {
            Integrations = [new("primary", "https://private.example.com", "model", "secret-marker",
                InputPricePerMillion: 1, OutputPricePerMillion: 2)],
            Routes = new() { ["analysis"] = [new("primary")] },
            CopilotDisabledTools = ["team_plan"]
        }, settings.Revision, default);
        var queue = new VerificationQueue(store, factory);
        return (store, factory, new(store, factory, queue, new Autopilot(store, factory, queue), null!));
    }

    [Fact]
    public async Task SettingsReaderReturnsOnlyAllowlistedValues()
    {
        var (_, _, copilot) = await Setup();
        var raw = await copilot.ReadTool("app_settings", null, Json("{}"), default);
        var data = Json(raw);
        Assert.Equal("en", data.GetProperty("language").GetString());
        Assert.Equal(1, data.GetProperty("integrationCount").GetInt32());
        Assert.Equal(1, data.GetProperty("configuredRouteCount").GetInt32());
        Assert.Contains("team_plan", raw);
        Assert.DoesNotContain("private", raw);
        Assert.DoesNotContain("secret-marker", raw);
        Assert.DoesNotContain("baseUrl", raw);
        Assert.DoesNotContain("secretId", raw);
        await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("app_settings", null, Json("""{"extra":true}"""), default));
    }

    [Fact]
    public async Task UsageReaderSeparatesUnknownCountsAndPagesFilteredGroups()
    {
        var (store, _, copilot) = await Setup();
        var now = DateTimeOffset.UtcNow;
        AiUsage[] rows = [
            new(Guid.NewGuid(), "analysis", "primary", "model", "succeeded", now, 10, 100, 80, 20, .25),
            new(Guid.NewGuid(), "analysis", "primary", "model", "failed", now, 20, 50, null, null, null),
            new(Guid.NewGuid(), "review", "other", "second", "succeeded", now.AddMonths(-2), 30, 30, 25, 5, .5)
        ];
        foreach (var row in rows) await store.Save("ai-usage", row.Id.ToString(), row, 0, default);
        var data = Json(await copilot.ReadTool("ai_usage_insights", null, Json("""{"period":"all","groupBy":"task","offset":0,"limit":1}"""), default));
        var total = data.GetProperty("total");
        Assert.Equal(3, total.GetProperty("attempts").GetInt32());
        Assert.Equal(105, total.GetProperty("reportedInputTokens").GetInt32());
        Assert.Equal(25, total.GetProperty("reportedOutputTokens").GetInt32());
        Assert.Equal(1, total.GetProperty("unknownTokenAttempts").GetInt32());
        Assert.Equal(1, total.GetProperty("unpricedAttempts").GetInt32());
        Assert.Equal(.75, total.GetProperty("estimatedCostUsd").GetDouble());
        Assert.Equal(1, data.GetProperty("nextOffset").GetInt32());
        var filtered = Json(await copilot.ReadTool("ai_usage_insights", null, Json("""{"period":"all","integrationId":"primary","groupBy":"model"}"""), default));
        Assert.Equal(2, filtered.GetProperty("total").GetProperty("attempts").GetInt32());
        Assert.Equal(1, filtered.GetProperty("groups").GetArrayLength());
        var month = Json(await copilot.ReadTool("ai_usage_insights", null, Json("""{"period":"month"}"""), default));
        Assert.Equal(2, month.GetProperty("total").GetProperty("attempts").GetInt32());
    }

    [Fact]
    public async Task EmbeddingOutputIsNotAnUnknownTokenCount()
    {
        var (store, _, copilot) = await Setup();
        var row = new AiUsage(Guid.NewGuid(), "embedding", "primary", "vector", "succeeded",
            DateTimeOffset.UtcNow, 10, 8, 8, null, null, Mode: "embedding");
        await store.Save("ai-usage", row.Id.ToString(), row, 0, default);
        var data = Json(await copilot.ReadTool("ai_usage_insights", null, Json("""{"task":"embedding"}"""), default));
        Assert.Equal(0, data.GetProperty("total").GetProperty("unknownTokenAttempts").GetInt32());
        Assert.Equal(1, data.GetProperty("total").GetProperty("unpricedAttempts").GetInt32());
        Assert.Equal(8, data.GetProperty("total").GetProperty("reportedInputTokens").GetInt64());
    }

    [Fact]
    public async Task McpAdvertisesAndExecutesUsageFilters()
    {
        var (_, _, copilot) = await Setup();
        var gateway = new McpGateway(copilot);
        var list = await gateway.Handle(Json("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}"""), default);
        var tools = Json(JsonSerializer.Serialize(list.Body)).GetProperty("result").GetProperty("tools");
        var usage = Assert.Single(tools.EnumerateArray(), t => t.GetProperty("name").GetString() == "ai_usage_insights");
        Assert.True(usage.GetProperty("inputSchema").GetProperty("properties").TryGetProperty("limit", out var limit), usage.GetRawText());
        Assert.Equal(50, limit.GetProperty("maximum").GetInt32());
        var call = await gateway.Handle(Json("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"ai_usage_insights","arguments":{"period":"all","groupBy":"day"}}}"""), default);
        Assert.False(Json(JsonSerializer.Serialize(call.Body)).GetProperty("result").GetProperty("isError").GetBoolean());
    }

    private sealed class NativeRouter : IAiRouter, IToolAiRouter
    {
        public bool ProjectScope;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<AiToolReply> CompleteWithTools(FactorySettings settings, string task, AiChatMessage[] messages,
            AiToolDefinition[] tools, CancellationToken ct)
        {
            if (ProjectScope)
            {
                Assert.DoesNotContain(tools, t => t.Name is "app_settings" or "ai_usage_insights");
                return Task.FromResult(new AiToolReply("Done", []));
            }
            Assert.Contains(tools, t => t.Name == "app_settings");
            var schema = Assert.Single(tools, t => t.Name == "ai_usage_insights").Parameters;
            Assert.Equal(50, schema.GetProperty("properties").GetProperty("limit").GetProperty("maximum").GetInt32());
            Assert.False(schema.TryGetProperty("required", out _));
            return Task.FromResult(new AiToolReply("Done", []));
        }
    }

    [Fact]
    public async Task NativeToolsAreScopedToSettingsAndExposeOptionalFilters()
    {
        var (store, factory, _) = await Setup();
        var ai = new NativeRouter();
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with
        {
            Integrations = [settings.Value.Integrations[0] with { NativeTools = true }],
            Routes = new() { ["copilot"] = [new("primary")] }
        }, settings.Revision, default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        await copilot.Turn(new("settings", null, null), null, "Explain costs", default);
        ai.ProjectScope = true;
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        await copilot.Turn(new("project", project.Value.Id, null), null, "Explain project", default);
    }

    [Fact]
    public async Task InvalidArgumentsAndDisabledToolsAreRejected()
    {
        var (_, _, copilot) = await Setup();
        foreach (var args in new[] { """{"period":"year"}""", """{"limit":0}""", """{"limit":51}""",
            """{"offset":-1}""", """{"groupBy":"secret"}""", """{"task":42}""", """{"extra":true}""",
            """{"period":"all","period":"month"}""" })
            await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("ai_usage_insights", null, Json(args), default));
        var prefs = await copilot.Preferences(default);
        await copilot.SavePreferences(new(["ai_usage_insights"]), prefs.Revision, default);
        await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("ai_usage_insights", null, Json("{}"), default));
    }
}
