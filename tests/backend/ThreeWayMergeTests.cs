using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ThreeWayMergeTests
{
    [Theory]
    [InlineData("a\nb\nc", "A\nb\nc", "a\nb\nC", "A\nb\nC")]
    [InlineData("a\nb", "a\nx\nb", "a\nb\ny", "a\nx\nb\ny")]
    [InlineData("a\r\nb\r\nc\r\n", "A\r\nb\r\nc\r\n", "a\r\nb\r\nC\r\n", "A\r\nb\r\nC\r\n")]
    public void MergesIndependentLineChanges(string basis, string ours, string theirs, string expected)
    {
        var result = ThreeWayText.Merge(basis, ours, theirs);
        Assert.False(result.Conflict);
        Assert.Equal(expected, result.Content);
    }

    [Fact]
    public void ConflictsOnOverlappingEditsAndDeleteVsEdit()
    {
        Assert.True(ThreeWayText.Merge("a\nb", "a\nX", "a\nY").Conflict);
        Assert.True(ThreeWayText.Merge("a", null, "changed").Conflict);
        Assert.True(ThreeWayText.Merge(null, "one", "two").Conflict);
        Assert.Null(ThreeWayText.Merge("a", "a", null).Content);
        Assert.False(ThreeWayText.Merge("a", "a", null).Conflict);
    }

    [Fact]
    public async Task ForkMergeRequiresCurrentRevisionsAndExplicitConflictResolution()
    {
        var store = new MemoryDocumentStore();
        var factory = new FactoryService(store, null!, null!);
        var merges = new ProjectMerges(store, factory);
        var ct = CancellationToken.None;
        var target = await factory.Create("App", "Brief", null, ["dotnet"], ct);
        target = await factory.Change(target.Value.Id, target.Revision, p => p with {
            Stage = ProjectStage.CodeReady, Red = new(false, "red", DateTimeOffset.UtcNow),
            Artifacts = [new("src/A.cs", "original")] }, ct);
        var source = await merges.Fork(target.Value.Id, target.Revision, "Candidate", ct);
        source = await factory.Change(source.Value.Id, source.Revision, p => p with { Artifacts = [new("src/A.cs", "theirs")] }, ct);
        target = await factory.Change(target.Value.Id, target.Revision, p => p with { Artifacts = [new("src/A.cs", "ours")] }, ct);
        var preview = await merges.Preview(target.Value.Id, source.Value.Id, source.Revision, ct);
        Assert.True(Assert.Single(preview.Files).Conflict);
        await Assert.ThrowsAsync<DomainException>(() => merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [], ct));
        await Assert.ThrowsAsync<ConcurrencyException>(() => merges.Apply(target.Value.Id, 0, source.Value.Id, source.Revision, [], ct));
        var merged = await merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision,
            [new("src/A.cs", "resolved")], ct);
        Assert.Equal("resolved", Assert.Single(merged.Value.Artifacts).Content);
        Assert.Equal(ProjectStage.CodeReady, merged.Value.Stage);
        Assert.Null(merged.Value.Green);
    }
    [Fact]
    public async Task CannotMergeImplementationAlongsideUnverifiedTests()
    {
        var store = new MemoryDocumentStore();
        var factory = new FactoryService(store, null!, null!);
        var merges = new ProjectMerges(store, factory);
        var target = await factory.Create("App", "Brief", null, ["dotnet"], default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p with {
            Stage = ProjectStage.CodeReady, Red = new(false, "red", DateTimeOffset.UtcNow),
            Artifacts = [new("src/A.cs", "old"), new("tests/A.cs", "old test")] }, default);
        var source = await merges.Fork(target.Value.Id, target.Revision, "Candidate", default);
        source = await factory.Change(source.Value.Id, source.Revision, p => p with {
            Artifacts = [new("src/A.cs", "new"), new("tests/A.cs", "new test")] }, default);
        await Assert.ThrowsAsync<DomainException>(() =>
            merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [], default));
    }

    [Fact]
    public async Task ForkOfReviewedProjectCanEditCodeWithoutInheritingGreenEvidence()
    {
        var store = new MemoryDocumentStore();
        var factory = new FactoryService(store, null!, null!);
        var merges = new ProjectMerges(store, factory);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        project = await factory.Change(project.Value.Id, project.Revision, p => p with {
            Stage = ProjectStage.Reviewed, Red = new(false, "red", DateTimeOffset.UtcNow),
            Green = new(true, "green", DateTimeOffset.UtcNow), Review = "approved",
            Artifacts = [new("src/A.cs", "original")] }, default);
        var fork = await merges.Fork(project.Value.Id, project.Revision, "Candidate", default);
        Assert.Equal(ProjectStage.CodeReady, fork.Value.Stage);
        Assert.Null(fork.Value.Green);
        Assert.Null(fork.Value.Review);
        Assert.NotNull(fork.Value.Red);
        var changed = fork.Value.ProposeArtifacts([new("src/A.cs", "changed")]);
        Assert.Equal("changed", Assert.Single(changed.Artifacts).Content);
    }

}
