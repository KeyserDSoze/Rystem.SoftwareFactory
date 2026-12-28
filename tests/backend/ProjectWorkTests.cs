using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ProjectWorkTests
{
    private sealed class Ai(params string[] replies) : IAiRouter
    {
        public List<string> Tasks { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Tasks.Add(task);
            if (replies.Length < Tasks.Count) throw new InvalidOperationException();
            return Task.FromResult(replies[Tasks.Count - 1]);
        }
    }
    private sealed class Replicas : ISettingsReplica
    {
        public Task Export(string p, string t, FactorySettings s, CancellationToken ct) => throw new NotSupportedException();
        public Task<FactorySettings> Import(string p, string t, CancellationToken ct) => throw new NotSupportedException();
    }
    private const string Design = """
      {"features":[{"id":"stock","name":"Stock","description":"Track stock","children":[],
      "acceptanceCriteria":["Stock is listed"],"flows":[{"id":"list","description":"List stock",
      "featureIds":["stock"],"steps":["Open stock"],"expected":"Listed"}]}]}
      """;
    private const string Review = """{"findings":[]}""";
    private const string Approve = """{"verdict":"approve","score":8,"reason":"Meets requirements","actions":[]}""";

    [Fact]
    public async Task ProjectRunRequiresReviewAndExplicitApplication()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai("Explore stock", Design, Review, Review, Approve);
        var factory = new FactoryService(store, ai, new Replicas());
        var engine = new ProjectWorkflow(store, factory, ai);
        var ct = CancellationToken.None;
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        var run = await engine.Start(project.Value.Id, project.Revision, "design", null, ct);
        await Assert.ThrowsAsync<DomainException>(() => engine.Apply(run.Value.Id, run.Revision, ct));
        while (run.Value.Phase is "brainstorm" or "create" or "review" or "decide")
            run = await engine.Step(run.Value.Id, run.Revision, ct);
        Assert.Equal("awaiting-approval", run.Value.Phase);
        Assert.Equal(ProjectStage.Draft, (await factory.Project(project.Value.Id, ct)).Value.Stage);
        run = await engine.Apply(run.Value.Id, run.Revision, ct);
        Assert.Equal("applied", run.Value.Phase);
        Assert.Equal(ProjectStage.DesignReady, (await factory.Project(project.Value.Id, ct)).Value.Stage);
        Assert.Equal(5, ai.Tasks.Count);
    }

    [Fact]
    public async Task ProjectManagerMustAddressEveryFindingAndCanRequestAnotherRound()
    {
        var store = new MemoryDocumentStore();
        var ai = new Ai("Explore stock", Design, """{"findings":[{"severity":"major","evidence":"No error flow","recommendation":"Add error flow"}]}""", Review,
            """{"verdict":"approve","score":9,"reason":"ok","actions":[]}""",
            """{"verdict":"revise","score":5,"reason":"Missing errors","actions":[{"finding":0,"decision":"accept","reason":"Valid","fix":"Add error flow"}]}""",
            Design, Review, Review, Approve);
        var factory = new FactoryService(store, ai, new Replicas());
        var engine = new ProjectWorkflow(store, factory, ai);
        var ct = CancellationToken.None;
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        var run = await engine.Start(project.Value.Id, project.Revision, "design", null, ct);
        run = await engine.Step(run.Value.Id, run.Revision, ct);
        run = await engine.Step(run.Value.Id, run.Revision, ct);
        run = await engine.Step(run.Value.Id, run.Revision, ct);
        run = await engine.Step(run.Value.Id, run.Revision, ct);
        await Assert.ThrowsAsync<DomainException>(() => engine.Step(run.Value.Id, run.Revision, ct));
        while (run.Value.Phase is "create" or "review" or "decide")
            run = await engine.Step(run.Value.Id, run.Revision, ct);
        Assert.Equal(2, run.Value.Versions.Length);
        Assert.Equal("awaiting-approval", run.Value.Phase);
    }

    [Fact]
    public async Task ContextSearchAndMemoryStayWithinProject()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai();
        var factory = new FactoryService(store, ai, new Replicas());
        var engine = new ProjectWorkflow(store, factory, ai);
        var ct = CancellationToken.None;
        var one = await factory.Create("One", "Track stock", null, ["dotnet"], ct);
        var two = await factory.Create("Two", "Other", null, ["dotnet"], ct);
        await engine.Remember(one.Value.Id, "Global singleton", "rejected", "Avoid shared state", ct);
        Assert.Single(await engine.Memory(one.Value.Id, ct));
        Assert.Empty(await engine.Memory(two.Value.Id, ct));
        var pack = await engine.Context(one.Value.Id, "stock", null, ct);
        Assert.InRange(pack.EstimatedTokens, 1, 12000);
        Assert.Single(pack.Decisions);
    }

    [Fact]
    public async Task TeamAutopilotRunsEachStageAndWaitsForVerifiedTests()
    {
        var store = new MemoryDocumentStore();
        var ai = new Ai("Explore", Design, Review, Review, Approve,
            """{"artifacts":[]}""", Review, Review, Approve,
            """{"artifacts":[{"path":"tests/backend/StockTests.cs","content":"stock test"}]}""", Review, Review, Approve,
            """{"artifacts":[{"path":"src/backend/Domains/Stock.cs","content":"stock code"}]}""", Review, Review, Approve,
            """{"review":"Coverage reviewed"}""", Review, Review, Approve);
        var factory = new FactoryService(store, ai, new Replicas());
        var engine = new ProjectWorkflow(store, factory, ai);
        var queue = new VerificationQueue(store, factory);
        var pilot = new Autopilot(store, factory, queue, engine);
        var ct = CancellationToken.None;
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        await pilot.Start(project.Value.Id, 1, ct, 100, true, true, true);
        for (var i = 0; i < 50; i++)
        {
            await pilot.Tick(ct);
            var job = await queue.Claim(ct);
            if (job is not null)
                await queue.Complete(job.Id, job.Lease!.Value, job.Phase == "red", job.Phase == "green", "Evidence", ct);
            if ((await pilot.Get(project.Value.Id, ct))!.Value.Status != "running") break;
        }
        Assert.Equal("completed", (await pilot.Get(project.Value.Id, ct))!.Value.Status);
        Assert.Equal(ProjectStage.Reviewed, (await factory.Project(project.Value.Id, ct)).Value.Stage);
        var runs = await engine.Runs(project.Value.Id, ct);
        Assert.Equal(5, runs.Length);
        Assert.All(runs, r => Assert.Equal("applied", r.Value.Phase));
        Assert.Equal(2, (await queue.ForProject(project.Value.Id, ct)).Length);
    }

    [Fact]
    public async Task VersionRestorePreservesTheCurrentRevisionAndRejectsStaleWrites()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai();
        var factory = new FactoryService(store, ai, new Replicas());
        var ct = CancellationToken.None;
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        var feature = new Feature("stock", "Stock", "Track stock", [], ["Listed"],
            [new("list", "List", ["stock"], ["Open"], "Listed")]);
        var updated = await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign([feature]), ct);
        var versions = await factory.Versions(project.Value.Id, ct);
        Assert.Equal(project.Revision, Assert.Single(versions).Revision);
        var restored = await factory.Restore(project.Value.Id, project.Revision, updated.Revision, ct);
        Assert.Equal(ProjectStage.Draft, restored.Value.Stage);
        Assert.Equal(2, (await factory.Versions(project.Value.Id, ct)).Length);
        await Assert.ThrowsAsync<ConcurrencyException>(() => factory.Restore(project.Value.Id, project.Revision, updated.Revision, ct));
    }

    [Fact]
    public async Task ForkedCandidateRequiresFreshReviewAndLeavesSourceUnchanged()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai("Explore", Design, Review, Review, Approve, Review, Review, Approve);
        var factory = new FactoryService(store, ai, new Replicas());
        var engine = new ProjectWorkflow(store, factory, ai); var ct = CancellationToken.None;
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        var run = await engine.Start(project.Value.Id, project.Revision, "design", null, ct);
        while (run.Value.Phase is "brainstorm" or "create" or "review" or "decide")
            run = await engine.Step(run.Value.Id, run.Revision, ct);
        var fork = await engine.Fork(run.Value.Id, run.Revision, 1, null, ct);
        Assert.Equal(run.Value.Id, fork.Value.ParentRunId);
        Assert.Equal("review", fork.Value.Phase);
        await Assert.ThrowsAsync<DomainException>(() => engine.Apply(fork.Value.Id, fork.Revision, ct));
        fork = await engine.Step(fork.Value.Id, fork.Revision, ct);
        fork = await engine.Step(fork.Value.Id, fork.Revision, ct);
        fork = await engine.Step(fork.Value.Id, fork.Revision, ct);
        Assert.Equal("awaiting-approval", fork.Value.Phase);
        Assert.Equal("awaiting-approval", (await engine.Get(run.Value.Id, ct)).Value.Phase);
    }

    [Fact]
    public async Task ScopedDesignCannotChangeOtherFeatures()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai(Design, Review, Review, Approve);
        var factory = new FactoryService(store, ai, new Replicas());
        var engine = new ProjectWorkflow(store, factory, ai); var ct = CancellationToken.None;
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        var stock = new Feature("stock", "Stock", "Track stock", [], ["Listed"], [new("list", "List", ["stock"], ["Open"], "Listed")]);
        var other = new Feature("other", "Other", "Other feature", [], ["Visible"], [new("other-flow", "Other", ["other"], ["Open"], "Visible")]);
        project = await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign([stock, other]), ct);
        var run = await engine.Start(project.Value.Id, project.Revision, "design", "stock", ct);
        while (run.Value.Phase is "create" or "review" or "decide")
            run = await engine.Step(run.Value.Id, run.Revision, ct);
        var invalid = System.Text.Json.JsonSerializer.Serialize(new { features = new[] { stock, other with { Name = "Changed" } } },
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        await Assert.ThrowsAsync<DomainException>(() => engine.Fork(run.Value.Id, run.Revision, 1, invalid, ct));
    }
}
