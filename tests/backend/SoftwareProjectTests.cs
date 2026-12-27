using Factory.Domains;
using Xunit;

namespace Factory.Tests;

public sealed class SoftwareProjectTests
{
    private static Feature Stock() => new("stock", "Stock", "Track items", [], ["Items can be tracked"],
        [new TestFlow("stock-flow", "Track stock", ["stock"], ["Add an item", "Read the item"], "The item is listed")]);
    private static SoftwareProject NewProject() => SoftwareProject.Create(Guid.NewGuid(), "Inventory", "Track stock");

    [Fact]
    public void DesignMustBeApprovedBeforeScripting()
    {
        var project = NewProject();
        Assert.Throws<DomainException>(() => project.SetScript([]));
        var designed = project.SetDesign([Stock()]);
        Assert.Throws<DomainException>(() => designed.SetScript([]));
        Assert.Equal(ProjectStage.DesignApproved, designed.ApproveDesign().Stage);
    }

    [Fact]
    public void ImplementationRequiresApprovedScriptAndFailingTests()
    {
        var project = NewProject().SetDesign([Stock()])
            .ApproveDesign().SetScript([new Artifact("specs/stock/spec.md", "# Stock")]).ApproveScript();
        Assert.Throws<DomainException>(() => project.SetCode([new Artifact("src/Stock.cs", "code")]));
        var withTests = project.SetTests([new Artifact("tests/StockTests.cs", "test")]);
        Assert.Throws<DomainException>(() => withTests.RecordRed(false, "passed"));
        var red = withTests.RecordRed(true, "Expected failing assertion");
        Assert.Equal(ProjectStage.RedVerified, red.Stage);
        Assert.Equal(ProjectStage.CodeReady, red.SetCode([new Artifact("src/Stock.cs", "code")]).Stage);
    }

    [Theory]
    [InlineData("../secret")]
    [InlineData("/etc/passwd")]
    [InlineData("src/../../secret")]
    [InlineData("C:\\secret")]
    [InlineData("src//file")]
    public void ArtifactsRejectUnsafePaths(string path)
    {
        Assert.Throws<DomainException>(() => Artifact.ValidatePath(path));
    }

    [Fact]
    public void GreenRequiresSuccessfulEvidence()
    {
        var p = NewProject().SetDesign([Stock()])
            .ApproveDesign().SetScript([new Artifact("specs/stock/spec.md", "# Stock")]).ApproveScript()
            .SetTests([new Artifact("tests/StockTests.cs", "test")]).RecordRed(true, "failed")
            .SetCode([new Artifact("src/Stock.cs", "code")]);
        Assert.Throws<DomainException>(() => p.RecordGreen(false, "failed"));
        Assert.Equal(ProjectStage.GreenVerified, p.RecordGreen(true, "passed").Stage);
    }
}
