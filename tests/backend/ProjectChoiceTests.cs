using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ProjectChoiceTests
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

    private const string Design = """{"features":[{"id":"stock","name":"Stock","description":"Track stock","children":[],"acceptanceCriteria":["Listed"],"flows":[{"id":"list","description":"List","featureIds":["stock"],"steps":["Open"],"expected":"Listed"}]}]}""";
    private const string Review = """{"findings":[]}""";
    private const string Decision = """{"verdict":"approve","score":9,"reason":"Good","actions":[],"choices":[{"question":"Which storage?","alternatives":["PostgreSQL","SQLite"],"recommended":0}]}""";

    [Fact]
    public async Task AlternativeRequiresNewCandidateAndReachesCreator()
    {
        var store = new MemoryDocumentStore();
        var ai = new Ai("ideas", Design, Review, Review, Decision, Design, Review, Review, Decision);
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Track stock", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, choiceMode: "before-apply");
        while (run.Value.Phase is "brainstorm" or "create" or "review" or "decide")
            run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("awaiting-choice", run.Value.Phase);
        await Assert.ThrowsAsync<DomainException>(() => work.Apply(run.Value.Id, run.Revision, default));
        await Assert.ThrowsAsync<DomainException>(() => work.ResolveChoices(run.Value.Id, run.Revision, [], default));
        var old = run.Revision;
        run = await work.ResolveChoices(run.Value.Id, run.Revision, [new(0, 1, null)], default);
        Assert.Equal("create", run.Value.Phase);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.ResolveChoices(run.Value.Id, old, [new(0, 0, null)], default));
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("SQLite", ai.Inputs[^1]);
    }

    [Fact]
    public async Task RecommendedChoiceCanProceedAndDisabledModeDoesNotPause()
    {
        foreach (var mode in new[] { "before-apply", "off" })
        {
            var store = new MemoryDocumentStore(); var ai = new Ai("ideas", Design, Review, Review, Decision);
            var factory = new FactoryService(store, ai, null!);
            var project = await factory.Create("App", "Track stock", null, ["dotnet"], default);
            var work = new ProjectWorkflow(store, factory, ai);
            var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, choiceMode: mode);
            while (run.Value.Phase is "brainstorm" or "create" or "review" or "decide")
                run = await work.Step(run.Value.Id, run.Revision, default);
            if (mode == "before-apply")
            {
                Assert.Equal("awaiting-choice", run.Value.Phase);
                run = await work.ResolveChoices(run.Value.Id, run.Revision, [new(0, 0, null)], default);
            }
            Assert.Equal("awaiting-approval", run.Value.Phase);
            await work.Apply(run.Value.Id, run.Revision, default);
        }
    }

    [Fact]
    public async Task AutopilotWaitsForChoiceAndResumesWithoutApplyingEarly()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai("ideas", Design, Review, Review, Decision);
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Track stock", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var pilot = new Autopilot(store, factory, new VerificationQueue(store, factory), work);
        await pilot.Start(project.Value.Id, 0, default, useTeamWorkflow: true, choiceMode: "before-apply");
        for (int i = 0; i < 15 && (await pilot.Get(project.Value.Id, default))!.Value.Status == "running"; i++)
            await pilot.Tick(default);
        Assert.Equal("waiting", (await pilot.Get(project.Value.Id, default))!.Value.Status);
        Assert.Equal(ProjectStage.Draft, (await factory.Project(project.Value.Id, default)).Value.Stage);
        var run = Assert.Single(await work.Runs(project.Value.Id, default));
        Assert.Equal("awaiting-choice", run.Value.Phase);
        await work.ResolveChoices(run.Value.Id, run.Revision, [new(0, 0, null)], default);
        await pilot.Resume(project.Value.Id, default);
        await pilot.Tick(default);
        Assert.Equal(ProjectStage.DesignReady, (await factory.Project(project.Value.Id, default)).Value.Stage);
    }

    [Fact]
    public async Task MalformedChoicesCannotBeApproved()
    {
        var store = new MemoryDocumentStore();
        var ai = new Ai("ideas", Design, Review, Review,
            """{"verdict":"approve","score":9,"reason":"Good","actions":[],"choices":[{"question":"Storage?","alternatives":["A","A"],"recommended":4}]}""");
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Track stock", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, choiceMode: "before-apply");
        while (run.Value.Phase != "decide") run = await work.Step(run.Value.Id, run.Revision, default);
        await Assert.ThrowsAsync<DomainException>(() => work.Step(run.Value.Id, run.Revision, default));
        Assert.Equal("decide", (await work.Get(run.Value.Id, default)).Value.Phase);
    }

    [Fact]
    public async Task AlternativeAtRoundLimitAllowsOnlyOneExtraRound()
    {
        var store = new MemoryDocumentStore();
        var ai = new Ai("ideas", Design, Review, Review, Decision, Design, Review, Review, Decision,
            Design, Review, Review, Decision);
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Track stock", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, choiceMode: "before-apply");
        for (int i = 0; i < 3; i++)
        {
            while (run.Value.Phase is "brainstorm" or "create" or "review" or "decide")
                run = await work.Step(run.Value.Id, run.Revision, default);
            Assert.Equal("awaiting-choice", run.Value.Phase);
            run = await work.ResolveChoices(run.Value.Id, run.Revision, [new(0, null, "Custom storage")], default);
        }
        Assert.Equal("exhausted", run.Value.Phase);
        Assert.True(run.Value.ChoiceExtraRoundUsed);
        Assert.Equal(3, run.Value.ChoiceAnswers!.Length);
        await Assert.ThrowsAsync<DomainException>(() => work.Apply(run.Value.Id, run.Revision, default));
    }

    [Fact]
    public async Task IndependentAcceptanceFinishesBeforeChoicesArePresented()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai("ideas", Design, Review, Decision, Review,
            """{"verdict":"approve","score":9,"reason":"Accepted","actions":[]}""");
        var factory = new FactoryService(store, ai, null!);
        var settings = await factory.Settings(default);
        var preset = new ProjectTeamPreset("team", "Team", "design", null,
            new(CreatorRoleId: "functional-analyst", ReviewerRoleIds: ["reviewer"],
                ProjectManagerRoleId: "project-manager", MaxRounds: 2, MinimumScore: 7,
                Acceptance: new(["test-engineer"], "project-manager", 2, 8)));
        await factory.SaveSettings(settings.Value with { ProjectTeamPresets = [preset],
            ProjectTeamDefaults = new() { ["design"] = "team" } }, settings.Revision, default);
        var project = await factory.Create("App", "Track stock", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, choiceMode: "before-apply");
        while (run.Value.Phase is "brainstorm" or "create" or "review" or "decide" or "acceptance-review" or "acceptance-decide")
            run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("awaiting-choice", run.Value.Phase);
        Assert.Equal("approve", run.Value.Versions[^1].AcceptanceDecision!.Verdict);
    }
}
