using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ArtifactAnnotationTests
{
    private sealed class Ai(params string[] replies) : IAiRouter
    {
        public List<string> Inputs { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Inputs.Add(input);
            return Task.FromResult(replies[Inputs.Count - 1]);
        }
    }

    private static async Task<(MemoryDocumentStore Store, FactoryService Factory, Stored<SoftwareProject> Project)> Setup(Ai ai)
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        project = await factory.Change(project.Value.Id, project.Revision, p => p with {
            Artifacts = [new("src/Stock.cs", "class Stock { }")] }, default);
        return (store, factory, project);
    }

    [Fact]
    public async Task ThreadsAreAnchoredScopedAndRevisionChecked()
    {
        var (store, factory, project) = await Setup(new());
        var service = new ArtifactAnnotations(store, factory);
        var id = project.Value.Id;
        var thread = await service.Create(id, project.Revision, "src/Stock.cs", 6, "Stock", "Check invariants", default);
        Assert.False(thread.Value.Outdated);
        await Assert.ThrowsAsync<DomainException>(() => service.Create(id, project.Revision, "src/Stock.cs", 0, "Stock", "Wrong", default));
        var other = await factory.Create("Other", "Brief", null, ["dotnet"], default);
        Assert.Empty(await service.List(other.Value.Id, null, default));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.Reply(other.Value.Id, thread.Value.Id, thread.Revision, "Wrong project", default));
        var reply = await service.Reply(id, thread.Value.Id, thread.Revision, "Will check", default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => service.Resolve(id, thread.Value.Id, thread.Revision, true, default));
        var resolved = await service.Resolve(id, thread.Value.Id, reply.Revision, true, default);
        Assert.True(resolved.Value.Resolved);
        await factory.Change(id, project.Revision, p => p with { Artifacts = [new("src/Stock.cs", "class Inventory { }")] }, default);
        Assert.True(Assert.Single(await service.List(id, "src/Stock.cs", default)).Value.Outdated);
        await Assert.ThrowsAsync<ConcurrencyException>(() => service.Create(id, project.Revision, "src/Stock.cs", 6, "Stock", "Stale", default));
    }

    [Fact]
    public async Task CopilotProposesAnAnnotationWithoutCreatingItUntilApproved()
    {
        var ai = new Ai("""{"tool":"propose_annotation","args":{"path":"src/Stock.cs","start":6,"quote":"Stock","body":"Check invariants"}}""");
        var (store, factory, project) = await Setup(ai);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var service = new ArtifactAnnotations(store, factory);
        var turn = await copilot.Turn(new("project", project.Value.Id, "src/Stock.cs"), null, "Review stock", default);
        var proposal = turn.Value.Messages.Last().ProposalId!.Value;
        Assert.Empty(await service.List(project.Value.Id, null, default));
        await copilot.DecideAnnotation(proposal, false, false, default);
        Assert.Equal("Check invariants", Assert.Single(await service.List(project.Value.Id, null, default)).Value.Messages[0].Body);
        await Assert.ThrowsAsync<DomainException>(() => copilot.DecideAnnotation(proposal, false, false, default));
        await copilot.DecideAnnotation(proposal, true, false, default);
        Assert.Empty(await service.List(project.Value.Id, null, default));
    }
    [Fact]
    public async Task OnlyOpenThreadsEnterTheNextWorkStep()
    {
        var ai = new Ai("Explore stock");
        var (store, factory, project) = await Setup(ai);
        var annotations = new ArtifactAnnotations(store, factory);
        var open = await annotations.Create(project.Value.Id, project.Revision, "src/Stock.cs", 6, "Stock", "Check invariants", default);
        var closed = await annotations.Create(project.Value.Id, project.Revision, "src/Stock.cs", 0, "class", "Already handled", default);
        await annotations.Resolve(project.Value.Id, closed.Value.Id, closed.Revision, true, default);
        var context = await new ProjectWorkflow(store, factory, ai).Context(project.Value.Id, "stock", null, default);
        Assert.Equal(open.Value.Id, Assert.Single(context.Annotations!).Id);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default);
        await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Check invariants", ai.Inputs[0]);
        Assert.DoesNotContain("Already handled", ai.Inputs[0]);
    }

    [Fact]
    public async Task AppliedProposalCannotBeUndoneAfterAReply()
    {
        var ai = new Ai("""{"tool":"propose_annotation","args":{"path":"src/Stock.cs","start":6,"quote":"Stock","body":"Check invariants"}}""");
        var (store, factory, project) = await Setup(ai);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var turn = await copilot.Turn(new("project", project.Value.Id, "src/Stock.cs"), null, "Review stock", default);
        var proposal = await copilot.DecideAnnotation(turn.Value.Messages.Last().ProposalId!.Value, false, false, default);
        var annotations = new ArtifactAnnotations(store, factory);
        await annotations.Reply(project.Value.Id, proposal.ThreadId!.Value, proposal.ThreadRevision!.Value, "Follow up", default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => copilot.DecideAnnotation(proposal.Id, true, false, default));
    }

    [Fact]
    public async Task CopilotStatusProposalIsRevisionCheckedAndReversible()
    {
        var storeAi = new Ai();
        var (store, factory, project) = await Setup(storeAi);
        var annotations = new ArtifactAnnotations(store, factory);
        var thread = await annotations.Create(project.Value.Id, project.Revision, "src/Stock.cs", 6, "Stock", "Check", default);
        await Assert.ThrowsAsync<DomainException>(() => annotations.SetStatus(project.Value.Id, thread.Value.Id, thread.Revision, "unknown", default));
        var ai = new Ai(System.Text.Json.JsonSerializer.Serialize(new { tool = "propose_annotation_status",
            args = new { threadId = thread.Value.Id, status = "later" } }));
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var turn = await copilot.Turn(new("project", project.Value.Id, null), null, "Defer comment", default);
        var proposal = await copilot.DecideAnnotation(turn.Value.Messages.Last().ProposalId!.Value, false, false, default);
        Assert.Equal("later", (await annotations.Read(project.Value.Id, thread.Value.Id, default)).Value.Status);
        await copilot.DecideAnnotation(proposal.Id, true, false, default);
        Assert.Equal("open", (await annotations.Read(project.Value.Id, thread.Value.Id, default)).Value.Status);
    }

}
