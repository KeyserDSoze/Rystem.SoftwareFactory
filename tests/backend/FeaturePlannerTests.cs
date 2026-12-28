using Factory.Domains;
using Xunit;

namespace Factory.Tests;

public sealed class FeaturePlannerTests
{
    private static Feature F(string id, params string[] dependencies) => new(id, id, "Description", [],
        ["Criterion"], [new(id + "-flow", "Scenario", [id], ["Act"], "Result")], dependencies);

    [Fact]
    public void OrdersDependenciesAndIncludesCrossFeatureFlows()
    {
        var a = F("a");
        var b = F("b", "a");
        var cross = new TestFlow("cross", "Both", ["a", "b"], ["Act"], "Result");
        a = a with { Flows = [.. a.Flows!, cross] };
        var project = SoftwareProject.Create(Guid.NewGuid(), "Project", "Brief").SetDesign([b, a]);
        var plan = FeaturePlanner.Plan(project.Features);
        Assert.Equal(["a", "b"], plan.Select(x => x.Id).ToArray());
        Assert.Contains("cross", plan[0].FlowIds);
        Assert.Contains("cross", plan[1].FlowIds);
    }

    [Fact]
    public void RejectsCyclesAndMissingDependencies()
    {
        var project = SoftwareProject.Create(Guid.NewGuid(), "Project", "Brief");
        Assert.Throws<DomainException>(() => project.SetDesign([F("a", "b"), F("b", "a")]));
        Assert.Throws<DomainException>(() => project.SetDesign([F("a", "missing")]));
    }
}
