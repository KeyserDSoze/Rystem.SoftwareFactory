using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class DesignMergeTests
{
    private static Feature Feature(string id, string? name = null) =>
        new(id, name ?? id, "Description", [], ["Accepted"], [new(id + "-flow", "Flow", [id], ["Open"], "Result")]);

    [Fact]
    public async Task IndependentSubtreesMergeAndInvalidateApproval()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var merges = new DesignMerges(store, factory);
        var target = await factory.Create("App", "Brief", null, ["dotnet"], default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetDesign([Feature("a"), Feature("b")]).ApproveDesign(), default);
        var source = await merges.Fork(target.Value.Id, target.Revision, "Alternative", default);
        Assert.Equal(ProjectStage.DesignReady, source.Value.Stage);
        source = await factory.Change(source.Value.Id, source.Revision, p => p.SetDesign([Feature("a"), Feature("b", "Incoming")]), default);
        target = await factory.Change(target.Value.Id, target.Revision, p => (p with { Stage = ProjectStage.DesignReady }).SetDesign([Feature("a", "Local"), Feature("b")]).ApproveDesign(), default);
        var preview = await merges.Preview(target.Value.Id, source.Value.Id, source.Revision, default);
        Assert.False(Assert.Single(preview.Changes).Conflict);
        var result = await merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [], null, default);
        Assert.Equal(ProjectStage.DesignReady, result.Value.Stage);
        Assert.Equal(["Local", "Incoming"], result.Value.Features.Select(f => f.Name));
        Assert.Single(await merges.Forks(target.Value.Id, default));
        Assert.Empty(await new ProjectMerges(store, factory).Forks(target.Value.Id, default));
    }

    [Fact]
    public async Task ConflictsAndStaleRevisionsRequireExplicitResolution()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var merges = new DesignMerges(store, factory);
        var target = await factory.Create("App", "Brief", null, ["dotnet"], default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetDesign([Feature("a"), Feature("b"), Feature("c")]), default);
        var source = await merges.Fork(target.Value.Id, target.Revision, "Alternative", default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetDesign([Feature("b"), Feature("a", "Local"), Feature("c")]), default);
        source = await factory.Change(source.Value.Id, source.Revision, p => p.SetDesign([Feature("a", "Incoming"), Feature("c"), Feature("b")]), default);
        var preview = await merges.Preview(target.Value.Id, source.Value.Id, source.Revision, default);
        Assert.True(preview.OrderConflict);
        Assert.True(Assert.Single(preview.Changes).Conflict);
        await Assert.ThrowsAsync<DomainException>(() => merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [], null, default));
        await Assert.ThrowsAsync<ConcurrencyException>(() => merges.Apply(target.Value.Id, 0, source.Value.Id, source.Revision, [], null, default));
        await Assert.ThrowsAsync<ConcurrencyException>(() => merges.Preview(target.Value.Id, source.Value.Id, 0, default));
        var result = await merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [new("a", "theirs")], "theirs", default);
        Assert.Equal(["a", "c", "b"], result.Value.Features.Select(f => f.Id));
        Assert.Equal("Incoming", result.Value.Features[0].Name);
    }

    [Fact]
    public async Task DesignForkCannotIncludeScaffoldOrInvalidCrossFeatureReferences()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var merges = new DesignMerges(store, factory);
        var target = await factory.Create("App", "Brief", null, ["dotnet"], default);
        await Assert.ThrowsAsync<DomainException>(() => merges.Fork(target.Value.Id, target.Revision, "Draft", default));
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetDesign([Feature("a"), Feature("b")]), default);
        var source = await merges.Fork(target.Value.Id, target.Revision, "Alternative", default);
        var referencing = Feature("b") with { Flows = [new("b-flow", "Flow", ["a", "b"], ["Open"], "Result")] };
        source = await factory.Change(source.Value.Id, source.Revision, p => p.SetDesign([Feature("a"), referencing]), default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetDesign([Feature("b")]), default);
        await Assert.ThrowsAsync<DomainException>(() => merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [], null, default));
    }

    [Fact]
    public void LegacyTeamDataIsReadAndWrittenWithCurrentNames()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var profile = JsonSerializer.Deserialize<ProjectTeamProfile>("""{"kind":"design","creatorRoleId":"a","reviewerRoleIds":["b"],"directorRoleId":"manager"}""", options)!;
        Assert.Equal("manager", profile.ProjectManagerRoleId);
        var settings = JsonSerializer.Deserialize<FactorySettings>("""{"language":"en","integrations":[],"routes":{},"roles":[],"editorialProfiles":[{"kind":"design","creatorRoleId":"a","reviewerRoleIds":["b"],"directorRoleId":"manager"}]}""", options)!;
        Assert.Equal("manager", Assert.Single(settings.ProjectTeamProfiles!).ProjectManagerRoleId);
        var lineup = JsonSerializer.Deserialize<WorkLineup>("""{"creator":{"id":"a","instructions":"x","task":"analysis"},"reviewers":[],"director":{"id":"manager","instructions":"x","task":"review"},"maxRounds":2,"minimumScore":7}""", options)!;
        Assert.Equal("manager", lineup.ProjectManager.Id);
        var serialized = JsonSerializer.Serialize(settings, options);
        Assert.Contains("projectTeamProfiles", serialized); Assert.DoesNotContain("editorialProfiles", serialized);
        Assert.DoesNotContain("directorRoleId", serialized);
        Assert.DoesNotContain("\"director\"", JsonSerializer.Serialize(lineup, options));
    }

    [Fact]
    public async Task ReorderingAloneCanBeMerged()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var merges = new DesignMerges(store, factory);
        var target = await factory.Create("App", "Brief", null, ["dotnet"], default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetDesign([Feature("a"), Feature("b")]), default);
        var source = await merges.Fork(target.Value.Id, target.Revision, "Alternative", default);
        source = await factory.Change(source.Value.Id, source.Revision, p => p.SetDesign([Feature("b"), Feature("a")]), default);
        var preview = await merges.Preview(target.Value.Id, source.Value.Id, source.Revision, default);
        Assert.Empty(preview.Changes); Assert.True(preview.OrderChanged); Assert.False(preview.OrderConflict);
        var result = await merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [], null, default);
        Assert.Equal(["b", "a"], result.Value.Features.Select(f => f.Id));
    }

    [Fact]
    public void LegacyAutopilotSessionKeepsItsSettings()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var session = JsonSerializer.Deserialize<AutopilotSession>("""{"status":"stopped","useEditorial":true,"autoApplyEditorial":false}""", options)!;
        Assert.True(session.UseTeamWorkflow); Assert.False(session.AutoApplyTeamWork);
        var json = JsonSerializer.Serialize(session, options);
        Assert.Contains("useTeamWorkflow", json); Assert.DoesNotContain("useEditorial", json);
    }

    [Fact]
    public void CatalogHasUniqueRolesAndDoesNotScheduleThemByDefault()
    {
        var roles = SoftwareTeamCatalog.Roles;
        Assert.Equal(roles.Length, roles.Select(r => r.Id).Distinct().Count());
        Assert.All(roles, r => { Assert.Contains(r.Task, FactorySettings.Tasks); Assert.False(r.Profile().IncludeInDefaultSquads); });
        Assert.Contains(roles, r => r.Id == "project-manager");
    }
}
