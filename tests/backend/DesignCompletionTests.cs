using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class DesignCompletionTests
{
    private static Feature Feature(string id, params Feature[] children) => new(id, id, "Description " + id, children,
        ["Criterion " + id], [new("flow-" + id, "Flow " + id, [id], ["Act"], "Result")]);

    private sealed class Router : IAiRouter
    {
        public string Response = "";
        public string? Input;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Input = input;
            return Task.FromResult(Response);
        }
    }

    private static async Task<(FactoryService Factory, ProjectWorkflow Work, Stored<SoftwareProject> Project, Router Ai)> Setup()
    {
        var store = new MemoryDocumentStore(); var ai = new Router();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        project = await factory.Change(project.Value.Id, project.Revision,
            p => p.SetDesign([Feature("stock", Feature("count")), Feature("orders")]), default);
        return (factory, new(store, factory, ai), project, ai);
    }

    private static string Payload(params Feature[] features) =>
        JsonSerializer.Serialize(new { features }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public async Task CompletionAddsChildrenAndKeepsExistingDesignUntilApproval()
    {
        var (factory, work, project, ai) = await Setup();
        var run = await work.Start(project.Value.Id, project.Revision, "design", "stock", default, mode: "complete");
        ai.Response = Payload(Feature("stock", Feature("count"), Feature("reserve")));
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("review", run.Value.Phase);
        Assert.Contains("stock", ai.Input);
        Assert.Equal(project.Revision, (await factory.Project(project.Value.Id, default)).Revision);
        var candidate = run.Value.Versions[0].Candidate;
        Assert.Contains("orders", candidate);
        Assert.Contains("reserve", candidate);
        // Forks also enforce preservation before accepting an edited candidate.
        await Assert.ThrowsAsync<DomainException>(() => work.Fork(run.Value.Id, run.Revision, 1,
            Payload(Feature("stock"), Feature("orders")), default));
    }

    [Fact]
    public async Task ApprovedCompletionAddsOnlyMissingFeatures()
    {
        var (factory, work, project, ai) = await Setup();
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, mode: "complete");
        ai.Response = Payload(Feature("stock", Feature("count"), Feature("reserve")), Feature("orders"), Feature("reports"));
        run = await work.Step(run.Value.Id, run.Revision, default);
        while (run.Value.Phase is "review" or "decide")
        {
            ai.Response = run.Value.Phase == "review" ? """{"findings":[]}""" :
                """{"verdict":"approve","score":9,"reason":"Complete","actions":[]}""";
            run = await work.Step(run.Value.Id, run.Revision, default);
        }
        Assert.Equal("awaiting-approval", run.Value.Phase);
        await work.Apply(run.Value.Id, run.Revision, default);
        var updated = (await factory.Project(project.Value.Id, default)).Value;
        Assert.Equal(["stock", "orders", "reports"], updated.Features.Select(f => f.Id));
        Assert.Equal(["count", "reserve"], updated.Features[0].Children.Select(f => f.Id));
        Assert.Equal(Payload(project.Value.Features[1]), Payload(updated.Features[1]));
    }

    [Fact]
    public async Task CompletionRejectsChangesRemovalReorderingAndNoOp()
    {
        var (_, work, project, ai) = await Setup();
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "code", null, default, mode: "complete"));
        foreach (var features in new[] {
            new[] { Feature("stock"), Feature("orders") },
            new[] { Feature("orders"), Feature("stock", Feature("count")), Feature("new") },
            new[] { Feature("stock", Feature("count")), Feature("orders") },
            new[] { Feature("stock", Feature("count")) with { Description = "Changed" }, Feature("orders"), Feature("new") }
        })
        {
            var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, mode: "complete");
            ai.Response = Payload(features);
            await Assert.ThrowsAsync<DomainException>(() => work.Step(run.Value.Id, run.Revision, default));
        }
    }

    [Fact]
    public async Task CompletionRejectsConcurrentProjectChanges()
    {
        var (factory, work, project, _) = await Setup();
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, mode: "complete");
        await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign(p.Features), default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.Step(run.Value.Id, run.Revision, default));
    }
}
