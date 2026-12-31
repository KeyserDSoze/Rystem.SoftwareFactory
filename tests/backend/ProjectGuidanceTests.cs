using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ProjectGuidanceTests
{
    private sealed class Ai : IAiRouter
    {
        public string Input = "";
        public List<string> Inputs = [];
        public Func<Task>? DuringCall;
        public async Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Input = input; Inputs.Add(input);
            if (DuringCall is not null) { var action = DuringCall; DuringCall = null; await action(); }
            return task == "analysis"
            ? """{"features":[{"id":"stock","name":"Stock","description":"Track stock","children":[],"acceptanceCriteria":["Listed"],"flows":[{"id":"list","description":"List","featureIds":["stock"],"steps":["Open"],"expected":"Listed"}]}]}"""
            : "Ideas";
        }
    }

    [Fact]
    public async Task GuidanceIsProjectScopedRevisionCheckedAndRefreshedBetweenSteps()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var other = await factory.Create("Other", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var guidance = await work.SaveGuidance(project.Value.Id, "Use PostgreSQL", 0, default);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default);
        Assert.Equal("", (await work.Guidance(other.Value.Id, default)).Value.Text);
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Use PostgreSQL", ai.Input);
        var updated = await work.SaveGuidance(project.Value.Id, "Use SQLite", guidance.Revision, default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.SaveGuidance(project.Value.Id, "Stale", guidance.Revision, default));
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Use SQLite", ai.Input);
        Assert.DoesNotContain("Use PostgreSQL", ai.Input);
        Assert.Equal([guidance.Revision, updated.Revision], run.Value.GuidanceHistory!.Select(g => g.Guidance.Revision));
        Assert.Equal([1, 2], run.Value.GuidanceHistory!.Select(g => g.FirstCall));
        Assert.Equal("Use SQLite", (await work.Context(project.Value.Id, null, null, default)).Guidance!.Text);
    }

    [Fact]
    public async Task EditDuringProviderCallAppliesOnlyToTheNextStep()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var original = await work.SaveGuidance(project.Value.Id, "Original", 0, default);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default);
        ai.DuringCall = async () => { await work.SaveGuidance(project.Value.Id, "Updated", original.Revision, default); };
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Original", ai.Input);
        Assert.Equal(original.Revision, Assert.Single(run.Value.GuidanceHistory!).Guidance.Revision);
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Updated", ai.Input);
        Assert.Equal(2, run.Value.GuidanceHistory!.Length);
    }

    [Fact]
    public async Task GuidanceCanBeClearedAndIsBounded()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        await Assert.ThrowsAsync<DomainException>(() => work.SaveGuidance(project.Value.Id, new string('x', 8001), 0, default));
        var saved = await work.SaveGuidance(project.Value.Id, "Use DDD", 0, default);
        Assert.Equal("", (await work.SaveGuidance(project.Value.Id, "", saved.Revision, default)).Value.Text);
    }
}
