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
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        { Input = input; return Task.FromResult("Ideas"); }
    }

    [Fact]
    public async Task GuidanceIsProjectScopedRevisionCheckedAndFrozenForTheRun()
    {
        var store = new MemoryDocumentStore(); var ai = new Ai();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var other = await factory.Create("Other", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var guidance = await work.SaveGuidance(project.Value.Id, "Use PostgreSQL", 0, default);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default);
        await work.SaveGuidance(project.Value.Id, "Use SQLite", guidance.Revision, default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.SaveGuidance(project.Value.Id, "Stale", guidance.Revision, default));
        Assert.Equal("", (await work.Guidance(other.Value.Id, default)).Value.Text);
        await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Use PostgreSQL", ai.Input);
        Assert.DoesNotContain("Use SQLite", ai.Input);
        Assert.Equal("Use SQLite", (await work.Context(project.Value.Id, null, null, default)).Guidance!.Text);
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
