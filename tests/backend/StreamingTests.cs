using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;
using Xunit;

namespace Factory.Tests;

public sealed class StreamingTests
{
    private sealed class StreamAi : IAiRouter, IStreamingToolAiRouter
    {
        public int Calls;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct) =>
            throw new NotSupportedException();
        public async IAsyncEnumerable<AiStreamPart> StreamWithTools(FactorySettings settings, string task,
            AiChatMessage[] messages, AiToolDefinition[] tools, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            Calls++;
            if (Calls == 1) yield return new(null, new(null, [new("call", "project_summary", "{}")]));
            else { yield return new("Inventory"); yield return new(" summary"); yield return new(null, new("Inventory summary", [])); }
        }
    }

    [Fact]
    public async Task StreamUsesScopedToolsAndPersistsOnlyCompletedTurn()
    {
        var store = new MemoryDocumentStore(); var ai = new StreamAi(); var factory = new FactoryService(store, ai, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with
        {
            Integrations = [new("model", "https://api.example.com", "model", "key", NativeTools: true, StreamingTools: true)],
            Routes = new() { ["copilot"] = [new("model")] }
        }, settings.Revision, default);
        var project = await factory.Create("Inventory", "Brief", null, ["dotnet"], default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        Assert.True(await copilot.CanStream(default));
        var events = new List<CopilotStreamEvent>();
        await foreach (var e in copilot.StreamTurn(new("project", project.Value.Id, null), null, "Summarize", default)) events.Add(e);
        Assert.Equal("Inventory summary", string.Concat(events.Where(e => e.Kind == "delta").Select(e => e.Text)));
        var saved = Assert.Single(events, e => e.Kind == "complete").Session!;
        Assert.Contains("project_summary", saved.Value.Messages.Last().Tools);
        Assert.Equal("Inventory summary", saved.Value.Messages.Last().Text);
        Assert.Equal(2, ai.Calls);
    }

    private sealed class Handler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            const string data = """
                data: {"choices":[{"delta":{"tool_calls":[{"index":0,"id":"call","function":{"name":"project_","arguments":"{"}}]}}]}

                data: {"choices":[{"delta":{"tool_calls":[{"index":0,"function":{"name":"summary","arguments":"}"}}]},"finish_reason":"tool_calls"}]}

                data: {"choices":[],"usage":{"prompt_tokens":10,"completion_tokens":2}}

                data: [DONE]

                """;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(data, Encoding.UTF8, "text/event-stream") });
        }
    }
    private sealed class Clients : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler());
    }

    [Fact]
    public async Task RouterReassemblesToolFragmentsAndRecordsUsage()
    {
        var store = new MemoryDocumentStore();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:key"] = "secret" }).Build();
        var router = new AiRouter(new Clients(), config, store, NullLogger<AiRouter>.Instance);
        var settings = FactorySettings.Default() with
        {
            Integrations = [new("model", "https://api.example.com", "model", "key", NativeTools: true, StreamingTools: true,
                InputPricePerMillion: 2, OutputPricePerMillion: 4)],
            Routes = new() { ["copilot"] = [new("model")] }
        };
        AiToolReply? reply = null;
        await foreach (var p in router.StreamWithTools(settings, "copilot", [new("user", "hello")], [], default))
            if (p.Reply is not null) reply = p.Reply;
        var call = Assert.Single(reply!.ToolCalls);
        Assert.Equal("project_summary", call.Name); Assert.Equal("{}", call.Arguments);
        var usage = Assert.Single(await store.List<AiUsage>("ai-usage", default)).Value;
        Assert.Equal("succeeded", usage.Status); Assert.Equal(10, usage.InputTokens); Assert.Equal(2, usage.OutputTokens);
        var trace = Assert.Single(await store.List<AiRequestTrace>("ai-request-trace", default)).Value;
        Assert.Equal(usage.RequestId, trace.Id); Assert.Equal("stream", trace.Mode); Assert.Equal("succeeded", trace.Status);
        var attempt = Assert.Single(trace.Attempts);
        Assert.Equal(usage.Id, attempt.UsageId); Assert.True(attempt.Sent); Assert.False(attempt.RetryScheduled);
    }
}
