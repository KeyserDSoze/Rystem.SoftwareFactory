using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ProjectRoundChoicesTests
{
    private sealed class Ai(params string[] replies) : IAiRouter
    {
        public int Calls;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
            => Task.FromResult(replies[Calls++]);
    }
    private const string Design = """{"features":[{"id":"stock","name":"Stock","description":"Track stock","children":[],"acceptanceCriteria":["Listed"],"flows":[{"id":"list","description":"List","featureIds":["stock"],"steps":["Open"],"expected":"Listed"}]}]}""";
    private const string Review = """{"findings":[]}""";
    private const string Revise = """{"verdict":"revise","score":5,"reason":"Needs revision","actions":[],"choices":[{"question":"Storage?","alternatives":["PostgreSQL","SQLite"],"recommended":0}]}""";
    private const string Approve = """{"verdict":"approve","score":9,"reason":"Good","actions":[]}""";

    [Fact]
    public async Task RoundChoicePausesBeforeRevisionAndPreservesManagerVerdict()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai("ideas", Design, Review, Review, Revise, Design, Review, Review, Approve);
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Track stock", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, choiceMode: "loop");
        while (run.Value.Phase is "brainstorm" or "create" or "review" or "decide")
            run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("awaiting-choice", run.Value.Phase);
        Assert.Equal(1, run.Value.Round);
        run = await work.ResolveChoices(run.Value.Id, run.Revision, [new(0, 0, null)], default);
        Assert.Equal("create", run.Value.Phase);
        Assert.Equal(2, run.Value.Round);
        while (run.Value.Phase is "create" or "review" or "decide")
            run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("awaiting-approval", run.Value.Phase);
    }

    [Fact]
    public async Task AlternativeOnApprovedRoundRequiresAnotherCandidate()
    {
        const string approveWithChoice = """{"verdict":"approve","score":9,"reason":"Good","actions":[],"choices":[{"question":"Storage?","alternatives":["PostgreSQL","SQLite"],"recommended":0}]}""";
        var store = new MemoryDocumentStore(); var ai = new Ai("ideas", Design, Review, Review, approveWithChoice);
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Track stock", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, choiceMode: "loop");
        while (run.Value.Phase is "brainstorm" or "create" or "review" or "decide")
            run = await work.Step(run.Value.Id, run.Revision, default);
        await Assert.ThrowsAsync<DomainException>(() => work.Apply(run.Value.Id, run.Revision, default));
        run = await work.ResolveChoices(run.Value.Id, run.Revision, [new(0, 1, null)], default);
        Assert.Equal("create", run.Value.Phase);
        Assert.Equal(2, run.Value.Round);
        Assert.Equal("SQLite", Assert.Single(run.Value.ChoiceAnswers!).Answer);
    }

    [Fact]
    public async Task AutopilotWaitsForRoundChoice()
    {
        const string approveWithChoice = """{"verdict":"approve","score":9,"reason":"Good","actions":[],"choices":[{"question":"Storage?","alternatives":["PostgreSQL","SQLite"],"recommended":0}]}""";
        var store = new MemoryDocumentStore(); var ai = new Ai("ideas", Design, Review, Review, approveWithChoice);
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Track stock", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var pilot = new Autopilot(store, factory, new VerificationQueue(store, factory), work);
        await pilot.Start(project.Value.Id, 0, default, useTeamWorkflow: true, choiceMode: "loop");
        for (int i = 0; i < 15 && (await pilot.Get(project.Value.Id, default))!.Value.Status == "running"; i++)
            await pilot.Tick(default);
        Assert.Equal("waiting", (await pilot.Get(project.Value.Id, default))!.Value.Status);
        var run = Assert.Single(await work.Runs(project.Value.Id, default));
        await work.ResolveChoices(run.Value.Id, run.Revision, [new(0, 0, null)], default);
        await pilot.Resume(project.Value.Id, default);
        await pilot.Tick(default);
        Assert.Equal(ProjectStage.DesignReady, (await factory.Project(project.Value.Id, default)).Value.Stage);
    }
}
