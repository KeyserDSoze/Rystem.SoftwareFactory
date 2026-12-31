using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ProjectStakeholderTests
{
    private sealed class Router(params string[] replies) : IAiRouter
    {
        private int index;
        public List<string> Inputs { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Inputs.Add(input);
            return Task.FromResult(replies[index++]);
        }
    }

    private static ProjectStakeholders Set(string goal) => new([new("operator", "Operator", "Warehouse staff",
        [goal], ["Works on a shared terminal"])]);

    [Fact]
    public async Task StakeholdersAreScopedValidatedAndRefreshedBetweenSteps()
    {
        var store = new MemoryDocumentStore(); var ai = new Router("First ideas", """{"features":[{"id":"stock","name":"Stock","description":"Track stock","children":[],"acceptanceCriteria":["Listed"],"flows":[{"id":"list","description":"List","featureIds":["stock"],"steps":["Open"],"expected":"Listed"}]}]}""");
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var other = await factory.Create("Other", "Brief", null, ["dotnet"], default);
        var service = new ProjectStakeholderService(store, factory);
        var saved = await service.Save(project.Value.Id, 0, Set("Count stock"), default);
        Assert.Empty((await service.Get(other.Value.Id, default)).Value.Personas);
        await Assert.ThrowsAsync<ConcurrencyException>(() => service.Save(project.Value.Id, 0, Set("Stale"), default));
        await Assert.ThrowsAsync<DomainException>(() => service.Save(project.Value.Id, saved.Revision,
            new([new("bad id", "Name", "Role", [], [])]), default));
        await Assert.ThrowsAsync<DomainException>(() => service.Save(project.Value.Id, saved.Revision,
            new([Set("A").Personas[0], Set("B").Personas[0]]), default));
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default);
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Count stock", ai.Inputs[0]);
        var updated = await service.Save(project.Value.Id, saved.Revision, Set("Audit stock"), default);
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Audit stock", ai.Inputs[1]);
        Assert.Equal([saved.Revision, updated.Revision], run.Value.StakeholderHistory!.Select(x => x.Stakeholders.Revision));
    }

    [Fact]
    public async Task CopilotProposalRequiresApprovalAndRevisionCheckedUndo()
    {
        var store = new MemoryDocumentStore();
        var ai = new Router("""{"tool":"project_stakeholders","args":{}}""",
            """{"tool":"propose_stakeholders","args":{"personas":[{"id":"operator","name":"Operator","role":"Warehouse staff","goals":["Count stock"],"constraints":[]}]}}""");
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var service = new ProjectStakeholderService(store, factory);
        var turn = await copilot.Turn(new("project", project.Value.Id, null), null, "Add operator", default);
        var id = turn.Value.Messages.Last().ProposalId!.Value;
        Assert.Empty((await service.Get(project.Value.Id, default)).Value.Personas);
        Assert.Equal("pending", Assert.Single(await copilot.StakeholderProposals(project.Value.Id, default)).Status);
        var applied = await copilot.DecideStakeholders(id, false, false, default);
        Assert.Equal("operator", Assert.Single(applied.Value.Personas).Id);
        await service.Save(project.Value.Id, applied.Revision, Set("Changed"), default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => copilot.DecideStakeholders(id, true, false, default));
    }
}
