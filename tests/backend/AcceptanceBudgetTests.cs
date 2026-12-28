using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class AcceptanceBudgetTests
{
    private sealed class Ai(params string[] replies) : IAiRouter
    {
        public int Count;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct) =>
            Task.FromResult(replies[Count++]);
    }
    private const string Design = """{"features":[{"id":"stock","name":"Stock","description":"Track stock","children":[],"acceptanceCriteria":["Listed"],"flows":[{"id":"list","description":"List","featureIds":["stock"],"steps":["Open"],"expected":"Listed"}]}]}""";
    private const string Review = """{"findings":[]}""";
    private const string Approve = """{"verdict":"approve","score":9,"reason":"Good","actions":[]}""";
    private const string Revise = """{"verdict":"revise","score":4,"reason":"Needs work","actions":[]}""";

    private static ProjectTeamPreset Preset(ProjectWorkBudget? budget = null) =>
        new("team", "Team", "design", null, new(CreatorRoleId: "functional-analyst",
            ReviewerRoleIds: ["reviewer"], ProjectManagerRoleId: "project-manager", MaxRounds: 3,
            Acceptance: new(["test-engineer"], "project-manager", 2, 8), Budget: budget));

    [Fact]
    public async Task IndependentAcceptanceCanRequireAnotherCandidate()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai("ideas", Design, Review, Approve, Review, Revise,
            Design, Review, Approve, Review, Approve);
        var factory = new FactoryService(store, ai, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with { ProjectTeamPresets = [Preset()],
            ProjectTeamDefaults = new() { ["design"] = "team" } }, settings.Revision, default);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var workflow = new ProjectWorkflow(store, factory, ai);
        var run = await workflow.Start(project.Value.Id, project.Revision, "design", null, default);
        while (run.Value.Phase is not ("awaiting-approval" or "exhausted"))
            run = await workflow.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("awaiting-approval", run.Value.Phase);
        Assert.Equal(2, run.Value.Versions.Length);
        Assert.Equal("revise", run.Value.Versions[0].AcceptanceDecision!.Verdict);
        Assert.Equal("test-engineer", Assert.Single(run.Value.Versions[1].AcceptanceReviews!).RoleId);
        Assert.Equal("approve", run.Value.Versions[1].AcceptanceDecision!.Verdict);
    }

    [Fact]
    public async Task BrainstormSelectionIsRevisionCheckedBeforeCreation()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai("ideas", Design);
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default);
        while (run.Value.Phase == "brainstorm") run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("create", run.Value.Phase);
        await Assert.ThrowsAsync<DomainException>(() => work.SelectIdeas(run.Value.Id, run.Revision, [999], default));
        var selected = await work.SelectIdeas(run.Value.Id, run.Revision, [], default);
        Assert.Empty(selected.Value.SelectedIdeaIndexes!);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.SelectIdeas(run.Value.Id, run.Revision, [], default));
    }

    [Fact]
    public async Task CallBudgetStopsBeforeAnotherModelCall()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai("ideas");
        var factory = new FactoryService(store, ai, null!); var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with { ProjectTeamPresets = [Preset(new(MaxCalls: 1))],
            ProjectTeamDefaults = new() { ["design"] = "team" } }, settings.Revision, default);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default);
        run = await work.Step(run.Value.Id, run.Revision, default);
        await Assert.ThrowsAsync<DomainException>(() => work.Step(run.Value.Id, run.Revision, default));
        Assert.Equal(1, ai.Count);
    }

    [Fact]
    public async Task BudgetReservationsRetainUnknownCostsAndReleaseKnownDifferences()
    {
        var ledger = new AiBudgetLedger(new MemoryDocumentStore());
        var scope = new AiBudgetScope(Guid.NewGuid(), 1);
        var a = (await ledger.Reserve(scope, 0.7, default))!;
        Assert.Null(await ledger.Reserve(scope, 0.4, default));
        await ledger.Complete(a, 0.2);
        Assert.NotNull(await ledger.Reserve(scope, 0.7, default));
        Assert.Null(await ledger.Reserve(scope, 0.2, default));
        Assert.Equal(2, (await ledger.History(scope.RunId, default)).Length);
        using (AiBudgetContext.Enter(scope.RunId, 1)) Assert.Equal(scope, AiBudgetContext.Current);
        Assert.Null(AiBudgetContext.Current);
    }

    [Fact]
    public void CostBudgetRequiresBudgetAwareRouter()
    {
        var settings = FactorySettings.Default() with { ProjectTeamPresets = [Preset(new(MaxCostUsd: 1))] };
        settings.Validate();
        Assert.Throws<DomainException>(() => (settings with { ProjectTeamPresets = [Preset(new(MaxCostUsd: -1))] }).Validate());
    }
}
