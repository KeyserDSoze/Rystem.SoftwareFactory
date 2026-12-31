using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class AnnotationBatchTests
{
    private sealed class Ai(params string[] replies) : IAiRouter
    {
        private int index;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct) =>
            Task.FromResult(replies[index++]);
    }

    private static async Task<(MemoryDocumentStore Store, FactoryService Factory, Stored<SoftwareProject> Project,
        ArtifactAnnotations Annotations, Stored<AnnotationThread> First, Stored<AnnotationThread> Second)> Setup(Ai ai)
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        project = await factory.Change(project.Value.Id, project.Revision, p => p with {
            Artifacts = [new("src/Stock.cs", "class Stock { }")] }, default);
        var annotations = new ArtifactAnnotations(store, factory);
        var first = await annotations.Create(project.Value.Id, project.Revision, "src/Stock.cs", 6, "Stock", "Check invariants", default, tag: "Design");
        var second = await annotations.Create(project.Value.Id, project.Revision, "src/Stock.cs", 0, "class", "Check naming", default, tag: "Naming");
        return (store, factory, project, annotations, first, second);
    }

    [Fact]
    public async Task FiltersAreCaseInsensitiveAndBatchConflictsLeaveEveryThreadUnchanged()
    {
        var (_, _, project, annotations, first, second) = await Setup(new());
        var id = project.Value.Id;
        var found = await annotations.Search(id, new(null, "pending", "design", 0), default);
        Assert.Equal(first.Value.Id, Assert.Single(found.Items).Value.Id);
        await annotations.SetStatus(id, second.Value.Id, second.Revision, "later", default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => annotations.SetStatuses(id,
            [new(first.Value.Id, first.Revision, "handled"), new(second.Value.Id, second.Revision, "handled")], default));
        Assert.Equal("open", (await annotations.Read(id, first.Value.Id, default)).Value.Status);
        Assert.Equal("later", (await annotations.Read(id, second.Value.Id, default)).Value.Status);
        await Assert.ThrowsAsync<DomainException>(() => annotations.SetStatuses(id,
            [new(first.Value.Id, first.Revision, "handled"), new(first.Value.Id, first.Revision, "dismissed")], default));
    }

    [Fact]
    public async Task CopilotBatchRequiresApprovalAndUndoChecksEveryRevision()
    {
        var ai = new Ai();
        var (store, factory, project, annotations, first, second) = await Setup(ai);
        var reply = System.Text.Json.JsonSerializer.Serialize(new { tool = "propose_annotation_statuses",
            args = new { status = "handled", from = "open", tag = "", path = "", ids = new[] { first.Value.Id, second.Value.Id } } });
        var router = new Ai(reply);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), router);
        var turn = await copilot.Turn(new("project", project.Value.Id, null), null, "Handle both", default);
        var proposalId = turn.Value.Messages.Last().ProposalId!.Value;
        Assert.Equal("open", (await annotations.Read(project.Value.Id, first.Value.Id, default)).Value.Status);
        var proposal = await copilot.DecideAnnotation(proposalId, false, false, default);
        Assert.Equal(2, proposal.Changes!.Length);
        var changed = await annotations.Read(project.Value.Id, second.Value.Id, default);
        await annotations.Reply(project.Value.Id, second.Value.Id, changed.Revision, "Follow up", default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => copilot.DecideAnnotation(proposalId, true, false, default));
        Assert.Equal("handled", (await annotations.Read(project.Value.Id, first.Value.Id, default)).Value.Status);
    }
    [Fact]
    public async Task StoreBatchIsAtomicAndTagsRemainProjectScoped()
    {
        var (store, factory, project, annotations, first, second) = await Setup(new());
        await Assert.ThrowsAsync<ConcurrencyException>(() => store.SaveMany("artifact-annotation", [
            new DocumentUpdate<AnnotationThread>(first.Value.Id.ToString(), first.Value with { Status = "handled" }, first.Revision),
            new DocumentUpdate<AnnotationThread>(second.Value.Id.ToString(), second.Value with { Status = "handled" }, second.Revision + 1)
        ], default));
        Assert.Equal("open", (await annotations.Read(project.Value.Id, first.Value.Id, default)).Value.Status);
        var tagged = await annotations.SetTag(project.Value.Id, first.Value.Id, first.Revision, "  Architecture  ", default);
        Assert.Equal("Architecture", tagged.Value.Tag);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), new Ai());
        using var args = System.Text.Json.JsonDocument.Parse("""{"tag":"architecture","status":"open","offset":0}""");
        var result = await copilot.ReadTool("project_annotations", project.Value.Id, args.RootElement, default);
        Assert.Contains(first.Value.Id.ToString(), result);
        Assert.DoesNotContain(second.Value.Id.ToString(), result);
        var other = await factory.Create("Other", "Brief", null, ["dotnet"], default);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => annotations.SetStatuses(other.Value.Id,
            [new(first.Value.Id, tagged.Revision, "handled")], default));
    }

    [Fact]
    public async Task CrossKindWriteRejectsStaleProposalWithoutChangingThreads()
    {
        var (store, _, project, annotations, first, _) = await Setup(new());
        var proposalRevision = await store.Save("proposal-test", "p", new { Status = "pending" }, 0, default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => store.SaveMany<object>("artifact-annotation", [
            new(first.Value.Id.ToString(), first.Value with { Status = "handled" }, first.Revision),
            new("p", new { Status = "applied" }, proposalRevision + 1, "proposal-test")
        ], default));
        Assert.Equal("open", (await annotations.Read(project.Value.Id, first.Value.Id, default)).Value.Status);
    }

}
