using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class DesignRefineRewriteTests
{
    private static Feature Feature(string id, params Feature[] children) => new(id, id, "Description " + id, children,
        ["Criterion " + id], [new("flow-" + id, "Flow " + id, [id], ["Act"], "Result")]);

    private sealed class Router : IAiRouter
    {
        public string Response = "";
        public string? Input;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Input = input; return Task.FromResult(Response);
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

    [Theory]
    [InlineData("refine")]
    [InlineData("rewrite")]
    public async Task ObjectiveAndApprovalAreRequired(string mode)
    {
        var (factory, work, project, ai) = await Setup();
        foreach (var objective in new string?[] { null, " ", new('x', 4001) })
            await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "design", null,
                default, mode: mode, objective: objective));
        var run = await work.Start(project.Value.Id, project.Revision, "design", "stock", default,
            mode: mode, objective: "Clarify inventory limits");
        var stock = project.Value.Features[0];
        ai.Response = Payload(stock with { Description = "Inventory limits are explicit" });
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains("Clarify inventory limits", ai.Input);
        Assert.Equal("Clarify inventory limits", run.Value.Objective);
        while (run.Value.Phase is "review" or "decide")
        {
            ai.Response = run.Value.Phase == "review" ? """{"findings":[]}""" :
                """{"verdict":"approve","score":9,"reason":"Approved","actions":[]}""";
            run = await work.Step(run.Value.Id, run.Revision, default);
            Assert.Contains("Clarify inventory limits", ai.Input);
        }
        Assert.Equal("awaiting-approval", run.Value.Phase);
        await work.Apply(run.Value.Id, run.Revision, default);
        var updated = (await factory.Project(project.Value.Id, default)).Value;
        Assert.Equal("Inventory limits are explicit", updated.Features[0].Description);
        Assert.Equal("orders", updated.Features[1].Id);
    }

    [Fact]
    public async Task RefinePreservesStructureAndRewriteRetainsExistingIds()
    {
        var (factory, work, project, ai) = await Setup();
        var stock = project.Value.Features[0]; var orders = project.Value.Features[1];
        var refine = await work.Start(project.Value.Id, project.Revision, "design", null, default,
            mode: "refine", objective: "Improve clarity");
        ai.Response = Payload(orders, stock);
        await Assert.ThrowsAsync<DomainException>(() => work.Step(refine.Value.Id, refine.Revision, default));
        ai.Response = Payload(stock, orders);
        await Assert.ThrowsAsync<DomainException>(() => work.Step(refine.Value.Id, refine.Revision, default));
        var rewrite = await work.Start(project.Value.Id, project.Revision, "design", null, default,
            mode: "rewrite", objective: "Reorganize the design");
        ai.Response = Payload(stock, orders);
        await Assert.ThrowsAsync<DomainException>(() => work.Step(rewrite.Value.Id, rewrite.Revision, default));
        ai.Response = Payload(Feature("new"), orders);
        await Assert.ThrowsAsync<DomainException>(() => work.Step(rewrite.Value.Id, rewrite.Revision, default));
        ai.Response = Payload(orders, stock, Feature("reports"));
        rewrite = await work.Step(rewrite.Value.Id, rewrite.Revision, default);
        Assert.Equal("review", rewrite.Value.Phase);
        await Assert.ThrowsAsync<DomainException>(() => work.Fork(rewrite.Value.Id, rewrite.Revision, 1,
            Payload(Feature("new"), orders), default));
        await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign(p.Features), default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.Step(rewrite.Value.Id, rewrite.Revision, default));
    }
}
