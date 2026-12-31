using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotVersionReviewTests
{
    private sealed class Router : IAiRouter
    {
        public List<string> Tasks { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Tasks.Add(task);
            return Task.FromResult(task == "implementation" ? """{"content":"new code"}""" :
                """{"tool":"propose_file_regeneration","args":{"revision":3,"from":2,"path":"src/Stock.cs","instructions":"Improve stock handling"}}""");
        }
    }

    private static JsonElement Args(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static async Task<(MemoryDocumentStore Store, FactoryService Factory, Copilot Copilot, Guid Id, Router Ai)> Setup()
    {
        var store = new MemoryDocumentStore(); var ai = new Router();
        var factory = new FactoryService(store, ai, null!);
        var p = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        p = await factory.Change(p.Value.Id, p.Revision, x => x with {
            Stage = ProjectStage.RedVerified, Red = new(false, "Expected failure", DateTimeOffset.UtcNow),
            Artifacts = [new("src/Stock.cs", "old code"), new("src/credentials.json", "secret")] }, default);
        p = await factory.Change(p.Value.Id, p.Revision, x => x with {
            Stage = ProjectStage.GreenVerified, Green = new(true, "Passed", DateTimeOffset.UtcNow),
            Artifacts = [new("src/Stock.cs", "current code"), new("src/credentials.json", "secret")] }, default);
        var queue = new VerificationQueue(store, factory);
        return (store, factory, new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai), p.Value.Id, ai);
    }

    [Fact]
    public async Task ReaderReturnsPagedChangesAndSelectedFileWithoutExposingSensitiveContents()
    {
        var (_, _, copilot, id, _) = await Setup();
        var result = Args(await copilot.ReadTool("version_review", id, Args("""{"from":2}"""), default));
        Assert.Equal(3, result.GetProperty("to").GetInt64());
        Assert.Equal("src/Stock.cs", result.GetProperty("files")[0].GetProperty("path").GetString());
        var file = Args(await copilot.ReadTool("version_review", id, Args("""{"from":2,"path":"src/Stock.cs","offset":4}"""), default));
        Assert.Equal("code", file.GetProperty("fromText").GetString());
        Assert.Equal("ent code", file.GetProperty("toText").GetString());
        foreach (var input in new[] { """{"from":0}""", """{"from":2,"path":"src/credentials.json"}""",
            """{"from":2,"path":"../file"}""", """{"from":2,"offset":-1}""", """{"from":2,"extra":1}""",
            """{"from":2,"from":3}""" })
            await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("version_review", id, Args(input), default));
        await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("propose_file_regeneration", id, Args("{}"), default));
    }

    [Fact]
    public async Task CopilotProposalUsesImplementationRouteAndRequiresApproval()
    {
        var (store, factory, copilot, id, ai) = await Setup();
        var turn = await copilot.Turn(new("project", id, null), null, "Regenerate the stock file", default);
        var proposalId = turn.Value.Messages.Last().ProposalId!.Value;
        Assert.Equal(["copilot", "implementation"], ai.Tasks);
        Assert.Equal("current code", (await factory.Project(id, default)).Value.Artifacts[0].Content);
        var proposal = Assert.Single(await copilot.Proposals(id, default));
        Assert.Equal(proposalId, proposal.Id);
        Assert.Equal("new code", Assert.Single(proposal.Changes).After);
        var applied = await copilot.Decide(proposalId, false, false, default);
        Assert.Equal(ProjectStage.CodeReady, applied.Value.Stage);
        Assert.Equal("new code", applied.Value.Artifacts.Single(a => a.Path == "src/Stock.cs").Content);
        await copilot.Decide(proposalId, true, false, default);
        Assert.Equal("current code", (await factory.Project(id, default)).Value.Artifacts.Single(a => a.Path == "src/Stock.cs").Content);
    }

    [Fact]
    public async Task ReaderPagesPathsAndUtf16TextAndRejectsOutOfRangeOffsets()
    {
        var (_, factory, copilot, id, _) = await Setup();
        var current = await factory.Project(id, default);
        await factory.Change(id, current.Revision, p => p with {
            Artifacts = [.. p.Artifacts, new("src/Long.cs", new string('x', 800)),
                .. Enumerable.Range(0, 5).Select(i => new Artifact($"src/Extra{i}.cs", "added"))]
        }, default);
        var first = Args(await copilot.ReadTool("version_review", id, Args("""{"from":2}"""), default));
        Assert.Equal(3, first.GetProperty("files").GetArrayLength());
        Assert.Equal(3, first.GetProperty("nextOffset").GetInt32());
        var second = Args(await copilot.ReadTool("version_review", id, Args("""{"from":2,"offset":3}"""), default));
        Assert.Equal(4, second.GetProperty("to").GetInt64());
        var file = Args(await copilot.ReadTool("version_review", id,
            Args("""{"from":2,"path":"src/Long.cs","offset":350}"""), default));
        Assert.Equal(JsonValueKind.Null, file.GetProperty("fromText").ValueKind);
        Assert.Equal(350, file.GetProperty("toText").GetString()!.Length);
        Assert.Equal(700, file.GetProperty("nextOffset").GetInt32());
        foreach (var input in new[] { """{"from":2,"offset":99}""", """{"from":2,"path":"src/Long.cs","offset":801}""",
            """{"from":"2"}""", """{"from":2,"offset":"0"}""" })
            await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("version_review", id, Args(input), default));
    }

    [Fact]
    public async Task McpAdvertisesOnlyTheReadOnlyVersionTool()
    {
        var (_, _, copilot, _, _) = await Setup();
        var gateway = new McpGateway(copilot);
        var list = await gateway.Handle(Args("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}"""), default);
        var tools = Args(JsonSerializer.Serialize(list.Body)).GetProperty("result").GetProperty("tools").EnumerateArray().ToArray();
        var tool = tools.Single(t => t.GetProperty("name").GetString() == "version_review");
        Assert.Contains(tool.GetProperty("inputSchema").GetProperty("required").EnumerateArray(), x => x.GetString() == "from");
        Assert.DoesNotContain(tools, t => t.GetProperty("name").GetString() == "propose_file_regeneration");
    }
}
