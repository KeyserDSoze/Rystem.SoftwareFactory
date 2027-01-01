using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class DesignResolutionTests
{
    private static Feature Feature(string id, params Feature[] children) => new(id, id, "Description " + id, children,
        ["Criterion " + id], [new("flow-" + id, "Flow", [id], ["Act"], "Result")]);

    private sealed class Router : IAiRouter
    {
        public Feature[] Features = [];
        public string? LastInput;
        public bool Approve;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            LastInput = input;
            if (instruction.Contains("Resolve the selected"))
                return Task.FromResult(JsonSerializer.Serialize(new { features = Features }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            if (Approve && instruction.Contains("Independently review")) return Task.FromResult("""{"findings":[]}""");
            if (Approve && instruction.Contains("Decide on the candidate")) return Task.FromResult("""{"verdict":"approve","score":9,"reason":"Resolved","actions":[]}""");
            if (instruction.Contains("Independently review"))
                return Task.FromResult("""{"findings":[{"severity":"minor","evidence":"Unclear description","recommendation":"Clarify description"}]}""");
            return Task.FromResult("""{"verdict":"revise","score":4,"reason":"Clarify","actions":[{"finding":0,"decision":"accept","reason":"Valid","fix":"Clarify"},{"finding":1,"decision":"accept","reason":"Valid","fix":"Clarify"}]}""");
        }
    }

    private static async Task<(FactoryService Factory, ProjectWorkflow Work, Stored<SoftwareProject> Project, Router Ai, Stored<ProjectWorkRun> Source)> Setup()
    {
        var store = new MemoryDocumentStore(); var ai = new Router();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        project = await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign([Feature("stock"), Feature("orders")]), default);
        var work = new ProjectWorkflow(store, factory, ai);
        var source = await work.Start(project.Value.Id, project.Revision, "design", null, default, mode: "evaluate");
        while (source.Value.Phase is "review" or "decide") source = await work.Step(source.Value.Id, source.Revision, default);
        return (factory, work, project, ai, source);
    }

    [Fact]
    public async Task SelectedFindingsCreateReviewedProposalWithoutChangingSource()
    {
        var (factory, work, project, ai, source) = await Setup();
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, mode: "resolve",
            sourceRunId: source.Value.Id, sourceRunRevision: source.Revision, findingIndexes: [1]);
        Assert.Equal(1, Assert.Single(run.Value.Resolution!.Findings).Index);
        ai.Features = [Feature("stock") with { Description = "Clarified" }, Feature("orders")];
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Clarify description", ai.LastInput);
        Assert.Equal("review", run.Value.Phase);
        Assert.Equal(project.Revision, (await factory.Project(project.Value.Id, default)).Revision);
        Assert.Equal("evaluated", (await work.Get(source.Value.Id, default)).Value.Phase);
        ai.Approve = true;
        while (run.Value.Phase is "review" or "decide") run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("awaiting-approval", run.Value.Phase);
        await work.Apply(run.Value.Id, run.Revision, default);
        Assert.Equal("Clarified", (await factory.Project(project.Value.Id, default)).Value.Features[0].Description);
        Assert.Equal("evaluated", (await work.Get(source.Value.Id, default)).Value.Phase);
    }

    [Fact]
    public async Task InvalidSelectionsStaleSourcesAndStructuralChangesAreRejected()
    {
        var (factory, work, project, ai, source) = await Setup();
        foreach (var indexes in new int[][] { [], [-1], [99], [0, 0] })
            await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "design", null, default,
                mode: "resolve", sourceRunId: source.Value.Id, sourceRunRevision: source.Revision, findingIndexes: indexes));
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.Start(project.Value.Id, project.Revision, "design", null, default,
            mode: "resolve", sourceRunId: source.Value.Id, sourceRunRevision: source.Revision + 1, findingIndexes: [0]));
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, mode: "resolve",
            sourceRunId: source.Value.Id, sourceRunRevision: source.Revision, findingIndexes: [0]);
        ai.Features = [Feature("orders"), Feature("stock")];
        await Assert.ThrowsAsync<DomainException>(() => work.Step(run.Value.Id, run.Revision, default));
        ai.Features = project.Value.Features;
        await Assert.ThrowsAsync<DomainException>(() => work.Step(run.Value.Id, run.Revision, default));
        var updated = await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign(p.Features), default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.Start(project.Value.Id, updated.Revision, "design", null, default,
            mode: "resolve", sourceRunId: source.Value.Id, sourceRunRevision: source.Revision, findingIndexes: [0]));
    }

    [Fact]
    public async Task ResolutionRequiresMatchingProjectAndScope()
    {
        var (factory, work, project, ai, source) = await Setup();
        var other = await factory.Create("Other", "Brief", null, ["dotnet"], default);
        other = await factory.Change(other.Value.Id, other.Revision, p => p.SetDesign([Feature("stock")]), default);
        await Assert.ThrowsAsync<DomainException>(() => work.Start(other.Value.Id, other.Revision, "design", null, default,
            mode: "resolve", sourceRunId: source.Value.Id, sourceRunRevision: source.Revision, findingIndexes: [0]));
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "design", "stock", default,
            mode: "resolve", sourceRunId: source.Value.Id, sourceRunRevision: source.Revision, findingIndexes: [0]));

        var scoped = await work.Start(project.Value.Id, project.Revision, "design", "stock", default, mode: "evaluate");
        while (scoped.Value.Phase is "review" or "decide") scoped = await work.Step(scoped.Value.Id, scoped.Revision, default);
        var run = await work.Start(project.Value.Id, project.Revision, "design", "stock", default,
            mode: "resolve", sourceRunId: scoped.Value.Id, sourceRunRevision: scoped.Revision, findingIndexes: [0]);
        ai.Features = [Feature("stock") with { Description = "Clarified" }];
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("orders", run.Value.Versions[0].Candidate);
        ai.Approve = true;
        while (run.Value.Phase is "review" or "decide") run = await work.Step(run.Value.Id, run.Revision, default);
        await work.Apply(run.Value.Id, run.Revision, default);
        var updated = (await factory.Project(project.Value.Id, default)).Value;
        Assert.Equal("Clarified", updated.Features[0].Description);
        Assert.Equal(project.Value.Features[1].Description, updated.Features[1].Description);
    }

}
