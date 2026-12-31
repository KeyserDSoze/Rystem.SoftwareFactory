using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class VersionReviewTests
{
    private sealed class Ai(params string[] replies) : IAiRouter
    {
        public List<string> Inputs { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Inputs.Add(input);
            return Task.FromResult(replies[Inputs.Count - 1]);
        }
    }

    private static async Task<(MemoryDocumentStore Store, FactoryService Factory, Stored<SoftwareProject> Current)> Setup()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        project = await factory.Change(project.Value.Id, project.Revision, p => p with {
            Stage = ProjectStage.RedVerified, Artifacts = [new("src/Stock.cs", "old"), new("tests/Stock.cs", "test")],
            Red = new(false, "Expected failure", DateTimeOffset.UtcNow)
        }, default);
        project = await factory.Change(project.Value.Id, project.Revision, p => p with {
            Stage = ProjectStage.GreenVerified, Artifacts = [new("src/Stock.cs", "current"), new("tests/Stock.cs", "test")],
            Green = new(true, "Passed", DateTimeOffset.UtcNow)
        }, default);
        return (store, factory, project);
    }

    [Fact]
    public async Task CompareAndExplainUseSelectedRevisionsAndNeverMutate()
    {
        var (store, factory, current) = await Setup();
        var ai = new Ai("Current has the updated implementation.");
        var review = new VersionReview(store, factory, ai);
        var diff = await review.Compare(current.Value.Id, 2, current.Revision, default);
        Assert.Equal("modified", Assert.Single(diff.Files).Change);
        Assert.Equal("src/Stock.cs", diff.Files[0].Path);
        var explanation = await review.Explain(current.Value.Id, current.Revision, 2, current.Revision, "src/Stock.cs", "Compare behavior", default);
        Assert.Contains("updated", explanation);
        Assert.Contains("old", Assert.Single(ai.Inputs)); Assert.Contains("current", ai.Inputs[0]);
        Assert.Equal(current.Revision, (await factory.Project(current.Value.Id, default)).Revision);
        await Assert.ThrowsAsync<ConcurrencyException>(() => review.Explain(current.Value.Id, 2, 2, current.Revision, null, "Compare", default));
    }

    [Fact]
    public async Task RegenerationCreatesAReviewableProposalAndInvalidatesGreenOnlyWhenApplied()
    {
        var (store, factory, current) = await Setup();
        var ai = new Ai("""{"content":"regenerated"}""");
        var review = new VersionReview(store, factory, ai);
        var proposal = await review.Regenerate(current.Value.Id, current.Revision, 2, "src/Stock.cs", "Use the old behavior", default);
        Assert.Equal("current", proposal.Before); Assert.Equal("regenerated", proposal.After);
        Assert.Equal(proposal.Id, Assert.Single(await review.Proposals(current.Value.Id, default)).Id);
        var other = await factory.Create("Other", "Brief", null, ["dotnet"], default);
        Assert.Empty(await review.Proposals(other.Value.Id, default));
        Assert.Equal(current.Revision, (await factory.Project(current.Value.Id, default)).Revision);
        var copilot = new Copilot(store, factory, new VerificationQueue(store, factory),
            new Autopilot(store, factory, new VerificationQueue(store, factory)), ai);
        var applied = await copilot.Decide(proposal.Id, false, false, default);
        Assert.Equal(ProjectStage.CodeReady, applied.Value.Stage);
        Assert.NotNull(applied.Value.Red); Assert.Null(applied.Value.Green);
        Assert.Equal("regenerated", applied.Value.Artifacts.Single(a => a.Path == proposal.Path).Content);
        var undone = await copilot.Decide(proposal.Id, true, false, default);
        Assert.Equal(ProjectStage.GreenVerified, undone.Value.Stage);
        Assert.Equal("current", undone.Value.Artifacts.Single(a => a.Path == proposal.Path).Content);
        Assert.Equal("reverted", Assert.Single(await review.Proposals(current.Value.Id, default)).Status);
    }

    [Fact]
    public async Task RegeneratingTestsInvalidatesBothGatesAndImplementationRequiresRed()
    {
        var (_, _, current) = await Setup();
        var tests = current.Value.RegenerateArtifact(new("tests/Stock.cs", "new test"));
        Assert.Equal(ProjectStage.TestsReady, tests.Stage);
        Assert.Null(tests.Red); Assert.Null(tests.Green); Assert.Null(tests.Review);
        Assert.Throws<DomainException>(() => tests.RegenerateArtifact(new("src/Stock.cs", "new code")));
        Assert.Throws<DomainException>(() => current.Value.RegenerateArtifact(new("docs/missing.md", "text")));
    }

    [Fact]
    public async Task RejectsUnsafePathsStaleRevisionsAndInvalidModelOutput()
    {
        var (store, factory, current) = await Setup();
        var ai = new Ai("not json");
        var review = new VersionReview(store, factory, ai);
        await Assert.ThrowsAsync<DomainException>(() => review.Regenerate(current.Value.Id, current.Revision, 2, "../secret", "Fix", default));
        await Assert.ThrowsAsync<DomainException>(() => review.Regenerate(current.Value.Id, current.Revision, 2, "src/missing.cs", "Fix", default));
        await Assert.ThrowsAsync<ConcurrencyException>(() => review.Regenerate(current.Value.Id, 2, 2, "src/Stock.cs", "Fix", default));
        await Assert.ThrowsAsync<DomainException>(() => review.Regenerate(current.Value.Id, current.Revision, 2, "src/Stock.cs", "Fix", default));
        Assert.Empty(await store.List<CopilotProposal>("copilot-proposal", default));
    }
}
