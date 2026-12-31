using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotGuidanceTests
{
    private sealed class Router(string[] replies) : IAiRouter
    {
        private int index;
        public List<string> Inputs { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Inputs.Add(input);
            return Task.FromResult(replies[index++]);
        }
    }

    [Fact]
    public async Task GuidanceProposalRequiresApprovalAndCanBeUndone()
    {
        var store = new MemoryDocumentStore();
        var ai = new Router(["""{"tool":"project_guidance","args":{}}""",
            """{"tool":"propose_guidance","args":{"text":"Use PostgreSQL"}}"""]);
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var initial = await work.SaveGuidance(project.Value.Id, "Use DDD", 0, default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai, work);
        var session = await copilot.Turn(new("project", project.Value.Id, null), null, "Update guidance", default);
        Assert.Contains("Use DDD", ai.Inputs[1]);
        var id = session.Value.Messages.Last().ProposalId!.Value;
        Assert.Equal("Use DDD", (await work.Guidance(project.Value.Id, default)).Value.Text);
        var proposal = Assert.Single(await copilot.GuidanceProposals(project.Value.Id, default));
        Assert.Equal("pending", proposal.Status);
        var other = await factory.Create("Other", "Brief", null, ["dotnet"], default);
        Assert.Empty(await copilot.GuidanceProposals(other.Value.Id, default));
        await copilot.DecideGuidance(id, false, false, default);
        Assert.Equal("Use PostgreSQL", (await work.Guidance(project.Value.Id, default)).Value.Text);
        await copilot.DecideGuidance(id, true, false, default);
        Assert.Equal(initial.Value.Text, (await work.Guidance(project.Value.Id, default)).Value.Text);
        Assert.Equal("reverted", Assert.Single(await copilot.GuidanceProposals(project.Value.Id, default)).Status);
    }

    [Fact]
    public async Task StaleGuidanceProposalCannotOverwriteAnEdit()
    {
        var store = new MemoryDocumentStore();
        var ai = new Router(["""{"tool":"propose_guidance","args":{"text":"Proposed"}}"""]);
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai, work);
        var session = await copilot.Turn(new("project", project.Value.Id, null), null, "Update", default);
        var id = session.Value.Messages.Last().ProposalId!.Value;
        await work.SaveGuidance(project.Value.Id, "Concurrent", 0, default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => copilot.DecideGuidance(id, false, false, default));
        await copilot.DecideGuidance(id, false, true, default);
        Assert.Equal("Concurrent", (await work.Guidance(project.Value.Id, default)).Value.Text);
    }
}
