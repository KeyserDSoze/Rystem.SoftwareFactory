using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotDirectoryTests
{
    private sealed class JsonRouter : IAiRouter
    {
        private int calls;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            using var doc = JsonDocument.Parse(input);
            var tools = doc.RootElement.GetProperty("tools").EnumerateArray()
                .Select(t => t.GetProperty("id").GetString()).ToArray();
            calls++;
            if (calls == 1)
            {
                Assert.DoesNotContain("verification_results", tools);
                return Task.FromResult("""{"tool":"tools_of","args":{"query":"quality"}}""");
            }
            if (calls == 2)
            {
                Assert.Contains("verification_results", tools);
                return Task.FromResult("""{"tool":"verification_results","args":{}}""");
            }
            return Task.FromResult("""{"answer":"Reviewed."}""");
        }
    }

    [Fact]
    public async Task JsonProtocolUsesTheSamePageDiscovery()
    {
        var store = new MemoryDocumentStore(); var router = new JsonRouter();
        var factory = new FactoryService(store, router, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), router);
        var session = await copilot.Turn(new("project", project.Value.Id, null), null, "Review quality", default);
        Assert.Equal(["tools_of", "verification_results"], session.Value.Messages.Last().Tools);
    }

    private sealed class Router(bool streaming) : IAiRouter, IToolAiRouter, IStreamingToolAiRouter
    {
        public int Calls { get; private set; }
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
            => throw new NotSupportedException();

        private AiToolReply Reply(AiToolDefinition[] tools)
        {
            Calls++;
            Assert.Contains(tools, t => t.Name == "tools_of");
            if (Calls == 1)
            {
                Assert.DoesNotContain(tools, t => t.Name == "verification_results");
                return new(null, [new("discover", "tools_of", """{"query":"qualità"}""")]);
            }
            if (Calls == 2)
            {
                Assert.Contains(tools, t => t.Name == "verification_results");
                return new(null, [new("read", "verification_results", "{}")]);
            }
            return new("Verification reviewed.", []);
        }

        public Task<AiToolReply> CompleteWithTools(FactorySettings settings, string task, AiChatMessage[] messages,
            AiToolDefinition[] tools, CancellationToken ct)
        {
            Assert.False(streaming);
            return Task.FromResult(Reply(tools));
        }

        public async IAsyncEnumerable<AiStreamPart> StreamWithTools(FactorySettings settings, string task,
            AiChatMessage[] messages, AiToolDefinition[] tools,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            Assert.True(streaming);
            await Task.Yield();
            yield return new(null, Reply(tools));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeAndStreamingDiscoverBeforeUsingAnotherPage(bool streaming)
    {
        var store = new MemoryDocumentStore();
        var router = new Router(streaming);
        var factory = new FactoryService(store, router, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with
        {
            Integrations = [new("model", "https://api.example.com", "model", "secret", NativeTools: true, StreamingTools: true)],
            Routes = new() { ["copilot"] = [new("model")] }
        }, settings.Revision, default);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), router);
        var context = new CopilotContext("project", project.Value.Id, null);
        CopilotSession session;
        if (streaming)
        {
            Stored<CopilotSession>? saved = null;
            await foreach (var e in copilot.StreamTurn(context, null, "Review quality", default))
                if (e.Kind == "complete") saved = e.Session;
            session = saved!.Value;
        }
        else session = (await copilot.Turn(context, null, "Review quality", default)).Value;
        Assert.Equal(3, router.Calls);
        Assert.Equal(["tools_of", "verification_results"], session.Messages.Last().Tools);
        Assert.Equal("Verification reviewed.", session.Messages.Last().Text);
    }

    [Fact]
    public void DiscoveryAddsOnlyEnabledToolsWithinTheContext()
    {
        var tools = Copilot.Tools.Where(t => t.Id is "project_summary" or "verification_results" or "list_projects").ToArray();
        var directory = new CopilotToolDirectory("project", tools);
        Assert.True(directory.CanUse("project_summary"));
        Assert.False(directory.CanUse("verification_results"));
        Assert.Contains(directory.Discover("qualità"), t => t.Id == "verification_results");
        Assert.True(directory.CanUse("verification_results"));
        Assert.DoesNotContain(directory.Discover("routes"), t => t.Id == "propose_routes");
        Assert.False(directory.CanUse("propose_routes"));
    }

    [Fact]
    public void EmptyAndUnrelatedQueriesDoNotExposeTools()
    {
        var directory = new CopilotToolDirectory("projects", Copilot.Tools.Where(t => t.Id == "propose_design").ToArray());
        Assert.Empty(directory.Discover(""));
        Assert.Empty(directory.Discover("unrelatedword"));
        Assert.False(directory.CanUse("propose_design"));
    }
}
