using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ProjectEvaluationTests
{
    private sealed class Router : IAiRouter
    {
        public readonly List<string> Instructions = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Instructions.Add(instruction);
            if (instruction.Contains("Independently review"))
                return Task.FromResult("""{"findings":[{"severity":"major","evidence":"Missing validation","recommendation":"Validate input"}]}""");
            if (instruction.Contains("Decide on the candidate") || instruction.Contains("Evaluate the existing snapshot"))
                return Task.FromResult("""{"verdict":"revise","score":4,"reason":"Validation missing","actions":[{"finding":0,"decision":"accept","reason":"Required","fix":"Validate input"},{"finding":1,"decision":"accept","reason":"Required","fix":"Validate input"}]}""");
            throw new Exception("Evaluation must not generate a candidate.");
        }
    }

    private static async Task<(FactoryService Factory, ProjectWorkflow Work, Stored<SoftwareProject> Project, Router Router)> Setup()
    {
        var store = new MemoryDocumentStore(); var router = new Router();
        var factory = new FactoryService(store, router, null!);
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        var feature = new Feature("stock", "Stock", "Manage stock", [],
            ["Quantity cannot be negative"], [new("stock-flow", "Update stock", ["stock"], ["Enter quantity"], "Quantity saved")]);
        project = await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign([feature]), default);
        return (factory, new(store, factory, router), project, router);
    }

    [Fact]
    public async Task EvaluationReviewsExistingDesignWithoutCreatingOrApplying()
    {
        var (factory, work, project, router) = await Setup();
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, mode: "evaluate");
        Assert.Equal("review", run.Value.Phase);
        Assert.Equal("evaluate", run.Value.Mode);
        while (run.Value.Phase is "review" or "decide")
            run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("evaluated", run.Value.Phase);
        var version = Assert.Single(run.Value.Versions);
        Assert.Contains("stock", version.Candidate);
        Assert.Equal("revise", version.Decision!.Verdict);
        Assert.All(router.Instructions, i => Assert.DoesNotContain("Create the design deliverable", i));
        Assert.Equal(project.Revision, (await factory.Project(project.Value.Id, default)).Revision);
        await Assert.ThrowsAsync<DomainException>(() => work.Apply(run.Value.Id, run.Revision, default));
        await Assert.ThrowsAsync<DomainException>(() => work.Fork(run.Value.Id, run.Revision, 1, null, default));
    }

    private sealed class Sequence(params string[] replies) : IAiRouter
    {
        public int Calls;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
            => Task.FromResult(replies[Calls++]);
    }

    [Fact]
    public async Task IndependentAcceptanceEvaluatesTheSameSnapshotWithoutRewriting()
    {
        const string review = """{"findings":[]}""";
        const string revise = """{"verdict":"revise","score":4,"reason":"Needs work","actions":[]}""";
        var store = new MemoryDocumentStore(); var ai = new Sequence(review, revise, review, revise);
        var factory = new FactoryService(store, ai, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with {
            ProjectTeamPresets = [new("team", "Team", "design", null,
                new(CreatorRoleId: "functional-analyst", ReviewerRoleIds: ["reviewer"],
                    ProjectManagerRoleId: "project-manager", Acceptance: new(["test-engineer"], "project-manager")))],
            ProjectTeamDefaults = new() { ["design"] = "team" }
        }, settings.Revision, default);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var feature = new Feature("stock", "Stock", "Manage stock", [],
            ["Quantity cannot be negative"], [new("stock-flow", "Update stock", ["stock"], ["Enter quantity"], "Quantity saved")]);
        project = await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign([feature]), default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, mode: "evaluate");
        while (run.Value.Phase is "review" or "decide" or "acceptance-review" or "acceptance-decide")
            run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("evaluated", run.Value.Phase);
        Assert.Equal(4, ai.Calls);
        Assert.Equal("revise", Assert.Single(run.Value.Versions).AcceptanceDecision!.Verdict);
        Assert.Equal(project.Revision, (await factory.Project(project.Value.Id, default)).Revision);
    }

    [Fact]
    public async Task EvaluationRequiresExistingDeliverableAndCurrentRevision()
    {
        var (factory, work, project, _) = await Setup();
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "code", null, default, mode: "evaluate"));
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "design", null, default, choiceMode: "loop", mode: "evaluate"));
        var run = await work.Start(project.Value.Id, project.Revision, "design", "stock", default, mode: "evaluate");
        await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign(p.Features), default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.Step(run.Value.Id, run.Revision, default));
    }
}
