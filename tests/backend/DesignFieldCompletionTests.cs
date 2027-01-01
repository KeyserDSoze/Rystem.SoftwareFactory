using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class DesignFieldCompletionTests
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

    private static string Payload(params Feature[] features) =>
        JsonSerializer.Serialize(new { features }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static async Task<(FactoryService Factory, ProjectWorkflow Work, Stored<SoftwareProject> Project, Router Ai)> Setup()
    {
        var store = new MemoryDocumentStore(); var ai = new Router();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        project = await factory.Change(project.Value.Id, project.Revision,
            p => p.SetDesign([Feature("stock", Feature("count")), Feature("orders")]), default);
        return (factory, new(store, factory, ai), project, ai);
    }

    [Fact]
    public async Task AddsCriteriaFlowsAndDependenciesAfterReview()
    {
        var (factory, work, project, ai) = await Setup();
        var stock = project.Value.Features[0];
        var completed = stock with {
            AcceptanceCriteria = [.. stock.AcceptanceCriteria!, "Reject negative quantities"],
            Flows = [.. stock.Flows!, new("flow-negative", "Reject negative", ["stock"], ["Enter negative quantity"], "Rejected")],
            DependsOn = ["orders"]
        };
        var run = await work.Start(project.Value.Id, project.Revision, "design", "stock", default, mode: "complete-fields");
        ai.Response = Payload(completed);
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("stock", ai.Input);
        Assert.Equal("review", run.Value.Phase);
        Assert.Equal(project.Revision, (await factory.Project(project.Value.Id, default)).Revision);
        while (run.Value.Phase is "review" or "decide")
        {
            ai.Response = run.Value.Phase == "review" ? """{"findings":[]}""" :
                """{"verdict":"approve","score":9,"reason":"Complete","actions":[]}""";
            run = await work.Step(run.Value.Id, run.Revision, default);
        }
        Assert.Equal("awaiting-approval", run.Value.Phase);
        await work.Apply(run.Value.Id, run.Revision, default);
        var updated = (await factory.Project(project.Value.Id, default)).Value;
        Assert.Equal(2, updated.Features[0].AcceptanceCriteria!.Length);
        Assert.Equal(2, updated.Features[0].Flows!.Length);
        Assert.Equal(["orders"], updated.Features[0].DependsOn!);
        Assert.Equal(Payload(project.Value.Features[1]), Payload(updated.Features[1]));
    }

    [Fact]
    public async Task RejectsChangedExistingFieldsEntriesStructureAndNoOp()
    {
        var (_, work, project, ai) = await Setup();
        var stock = project.Value.Features[0]; var orders = project.Value.Features[1];
        var added = stock with { AcceptanceCriteria = [.. stock.AcceptanceCriteria!, "New criterion"] };
        foreach (var features in new[] {
            new[] { stock, orders },
            new[] { added with { Name = "Renamed" }, orders },
            new[] { added with { Description = "Changed" }, orders },
            new[] { added with { AcceptanceCriteria = ["Changed", "New criterion"] }, orders },
            new[] { added with { Flows = [stock.Flows![0] with { Expected = "Changed" }] }, orders },
            new[] { added with { Children = [] }, orders },
            new[] { orders, added },
            new[] { added with { AcceptanceCriteria = [.. stock.AcceptanceCriteria!, stock.AcceptanceCriteria![0]] }, orders },
            new[] { added with { DependsOn = ["missing"] }, orders }
        })
        {
            var run = await work.Start(project.Value.Id, project.Revision, "design", null, default, mode: "complete-fields");
            ai.Response = Payload(features);
            await Assert.ThrowsAsync<DomainException>(() => work.Step(run.Value.Id, run.Revision, default));
        }
    }

    [Fact]
    public async Task ScopedAndStaleCandidatesCannotChangeOtherFeatures()
    {
        var (factory, work, project, ai) = await Setup();
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "code", null, default, mode: "complete-fields"));
        var run = await work.Start(project.Value.Id, project.Revision, "design", "stock", default, mode: "complete-fields");
        var stock = project.Value.Features[0];
        ai.Response = Payload(stock with { AcceptanceCriteria = [.. stock.AcceptanceCriteria!, "New criterion"] });
        run = await work.Step(run.Value.Id, run.Revision, default);
        var other = project.Value.Features[1] with { AcceptanceCriteria = ["Changed"] };
        await Assert.ThrowsAsync<DomainException>(() => work.Fork(run.Value.Id, run.Revision, 1, Payload(stock, other), default));
        await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign(p.Features), default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.Step(run.Value.Id, run.Revision, default));
    }
}
