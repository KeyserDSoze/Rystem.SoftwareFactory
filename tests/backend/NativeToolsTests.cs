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

public sealed class NativeToolsTests
{
    private sealed class Handler : HttpMessageHandler
    {
        public string? Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Body = await request.Content!.ReadAsStringAsync(ct);
            return new(HttpStatusCode.OK) { Content = new StringContent("""
                {"choices":[{"message":{"content":null,"tool_calls":[{"id":"call-1","type":"function",
                "function":{"name":"list_projects","arguments":"{}"}}]}}]}
                """, Encoding.UTF8, "application/json") };
        }
    }
    private sealed class Clients(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }
    private sealed class NativeAi : IAiRouter, IToolAiRouter
    {
        public int Calls;
        public Task<string> Complete(FactorySettings s, string t, string i, string input, CancellationToken ct) => throw new NotSupportedException();
        public Task<AiToolReply> CompleteWithTools(FactorySettings s, string t, AiChatMessage[] messages, AiToolDefinition[] tools, CancellationToken ct)
        {
            Calls++;
            Assert.Contains(tools, x => x.Name == "list_projects");
            if (Calls == 1) return Task.FromResult(new AiToolReply(null, [new("call", "list_projects", "{}")]));
            Assert.Contains(messages, m => m.Role == "tool" && m.ToolCallId == "call");
            return Task.FromResult(new AiToolReply("No projects.", []));
        }
    }
    private sealed class Replicas : ISettingsReplica
    {
        public Task Export(string p, string t, FactorySettings s, CancellationToken ct) => throw new NotSupportedException();
        public Task<FactorySettings> Import(string p, string t, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task RouterSendsNativeFunctionsAndReadsToolCalls()
    {
        var handler = new Handler(); var store = new MemoryDocumentStore();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:secret"] = "secret" }).Build();
        var router = new AiRouter(new Clients(handler), config, store, NullLogger<AiRouter>.Instance);
        var settings = FactorySettings.Default() with {
            Integrations = [new("model", "https://api.example.com/v1", "model", "secret", NativeTools: true)],
            Routes = new() { ["copilot"] = [new("model")] } };
        var schema = JsonSerializer.SerializeToElement(new { type = "object" });
        var reply = await router.CompleteWithTools(settings, "copilot", [new("user", "List")],
            [new("list_projects", "List", schema)], default);
        Assert.Equal("list_projects", Assert.Single(reply.ToolCalls).Name);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("function", body.RootElement.GetProperty("tools")[0].GetProperty("type").GetString());
    }

    [Fact]
    public async Task NativeCopilotReturnsToolResultsToProvider()
    {
        var store = new MemoryDocumentStore(); var ai = new NativeAi();
        var factory = new FactoryService(store, ai, new Replicas());
        var settings = FactorySettings.Default() with {
            Integrations = [new("model", "https://api.example.com", "model", "secret", NativeTools: true)],
            Routes = new() { ["copilot"] = [new("model")] } };
        await factory.SaveSettings(settings, 0, default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var turn = await copilot.Turn(new("projects", null, null), null, "List projects", default);
        Assert.Equal("No projects.", turn.Value.Messages.Last().Text);
        Assert.Contains("list_projects", turn.Value.Messages.Last().Tools);
        Assert.Equal(2, ai.Calls);
    }
}
