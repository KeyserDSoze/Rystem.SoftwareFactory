using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ResearchAssessmentTests
{
    [Fact]
    public async Task AssessmentsAreRevisionCheckedAndIncludedInApprovedContext()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var project = (await factory.Create("Inventory", "Track stock", null, ["dotnet"], default)).Value.Id;
        var workspace = new ResearchWorkspace(store, factory, null!);
        var note = await workspace.Create(project, "Units", "Use integers", [
            new("https://docs.example.com/a", "Units are integers"),
            new("https://other.example.com/b", "Integer units")], default);
        var input = new ResearchAssessmentInput("reliable", "strong", "strong", "uncertain", "strong",
            "Maintained specification; compared with source 2.", [1]);
        var assessed = await workspace.AssessSource(note.Value.Id, note.Revision, 0, input, default);
        var assessment = Assert.Single(assessed.Value.SourceAssessments!);
        Assert.Equal(0, assessment.SourceIndex); Assert.Equal("reliable", assessment.Verdict);
        Assert.Equal([1], assessment.CorroboratingSourceIndexes);
        Assert.Equal("pending", assessed.Value.Status);
        await Assert.ThrowsAsync<ConcurrencyException>(() => workspace.AssessSource(note.Value.Id, note.Revision, 0, input, default));
        var approved = await workspace.Decide(note.Value.Id, assessed.Revision, true, "Reviewed", default);
        var work = new ProjectWorkflow(store, factory, null!);
        var context = await work.Context(project, "Units", null, default);
        Assert.Equal("reliable", Assert.Single(Assert.Single(context.Research!).SourceAssessments!).Verdict);
        var revised = await workspace.AssessSource(note.Value.Id, approved.Revision, 0,
            input with { Verdict = "mixed", Reason = "Publication date is uncertain." }, default);
        Assert.Equal("approved", revised.Value.Status);
        Assert.Single(revised.Value.SourceAssessments!);
        Assert.Equal("mixed", revised.Value.SourceAssessments![0].Verdict);
    }

    [Fact]
    public async Task InvalidAssessmentsCannotReferenceThemselvesOrOtherSources()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var project = (await factory.Create("App", "Brief", null, ["dotnet"], default)).Value.Id;
        var workspace = new ResearchWorkspace(store, factory, null!);
        var note = await workspace.Create(project, "Topic", "Finding", [new("https://example.com", "Claim")], default);
        var input = new ResearchAssessmentInput("undetermined", "uncertain", "strong", "unassessed", "strong", "Reason", [0]);
        await Assert.ThrowsAsync<DomainException>(() => workspace.AssessSource(note.Value.Id, note.Revision, 0, input, default));
        await Assert.ThrowsAsync<DomainException>(() => workspace.AssessSource(note.Value.Id, note.Revision, 0, input with { CorroboratingSourceIndexes = [4] }, default));
        await Assert.ThrowsAsync<DomainException>(() => workspace.AssessSource(note.Value.Id, note.Revision, 0, input with { CorroboratingSourceIndexes = [] }, default));
        await Assert.ThrowsAsync<DomainException>(() => workspace.AssessSource(note.Value.Id, note.Revision, 0, input with { Reason = "" }, default));
        Assert.Null((await workspace.List(project, default))[0].Value.SourceAssessments);
    }
}
