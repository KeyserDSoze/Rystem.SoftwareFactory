using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class RepositoryWorkflowTests
{
    private sealed class Source : ISourceRepository
    {
        public int Publications;
        public Task<RepositorySnapshot> Read(string repository, string branch, CancellationToken ct) =>
            Task.FromResult(new RepositorySnapshot("abc", [new("src/Existing.cs", "original")], ["image.png"]));
        public Task<RepositoryPublication> Publish(RepositorySource source, Artifact[] artifacts, string branch, bool pullRequest, CancellationToken ct)
        {
            Publications++;
            return Task.FromResult(new RepositoryPublication(branch, "commit", "https://github.com/example/repo/pull/1"));
        }
    }

    [Fact]
    public async Task ImportPreservesExistingFilesAndPublicationRequiresReviewedEvidence()
    {
        var store = new MemoryDocumentStore();
        var factory = new FactoryService(store, null!, null!);
        var source = new Source();
        var service = new RepositoryWorkflow(store, factory, source);
        var ct = CancellationToken.None;
        var project = await service.Import("Existing", "Extend inventory", null, ["dotnet"], "example/repo", "main", ct);
        Assert.Equal("original", Assert.Single(project.Value.Artifacts).Content);
        Assert.Equal("abc", project.Value.Repository!.Commit);
        await Assert.ThrowsAsync<DomainException>(() => service.Publish(project.Value.Id, project.Revision, "factory/change", true, ct));
        Assert.Equal(0, source.Publications);
        project = await factory.Change(project.Value.Id, project.Revision,
            p => p with { Stage = ProjectStage.Reviewed, Green = new(true, "passed", DateTimeOffset.UtcNow),
                Artifacts = [.. p.Artifacts, new("src/Change.cs", "updated")] }, ct);
        var result = await service.Publish(project.Value.Id, project.Revision, "factory/change", true, ct);
        Assert.Equal("factory/change", result.Branch);
        Assert.Equal(1, source.Publications);
        await Assert.ThrowsAsync<ConcurrencyException>(() => service.Publish(project.Value.Id, 0, "factory/change", true, ct));
    }

    [Theory]
    [InlineData("../repo", "main")]
    [InlineData("owner/repo", "../main")]
    [InlineData("owner/repo", "bad?ref")]
    [InlineData("owner/repo", "a//b")]
    public void RejectsUnsafeRepositoryReferences(string repository, string branch) =>
        Assert.Throws<DomainException>(() => RepositoryReferences.Validate(repository, branch));
}
