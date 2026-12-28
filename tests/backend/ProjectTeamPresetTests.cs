using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class ProjectTeamPresetTests
{
    private static ProjectTeamPreset Root(string id = "standard", string kind = "design") => new(id, "Standard", kind, null,
        new(CreatorRoleId: "functional-analyst", ReviewerRoleIds: ["reviewer"], ProjectManagerRoleId: "project-manager",
            MaxRounds: 3, MinimumScore: 8, MinimumReviewerAverage: 7, MinimumReviewerVotes: 1,
            ConsultantRoleIds: ["brainstormer"], CriteriaTargets: new() { ["coverage"] = 8 }));

    [Fact]
    public void InheritsFieldsAndSupportsExplicitClearing()
    {
        var settings = FactorySettings.Default() with {
            ProjectTeamPresets = [Root(), new("fast", "Fast", "design", "standard",
                new(MaxRounds: 1, MinimumReviewerVotes: 0, ClearReviewerAverage: true, ConsultantRoleIds: [], CriteriaTargets: new()))],
            ProjectTeamDefaults = new() { ["design"] = "fast" }
        };
        settings.Validate();
        var resolved = ProjectTeamPresetRules.Resolve(settings, "design")!;
        Assert.Equal("functional-analyst", resolved.CreatorRoleId);
        Assert.Equal("project-manager", resolved.ProjectManagerRoleId);
        Assert.Equal(1, resolved.MaxRounds); Assert.Equal(8, resolved.MinimumScore);
        Assert.Null(resolved.MinimumReviewerAverage); Assert.Empty(resolved.ConsultantRoleIds!);
        Assert.Empty(resolved.CriteriaTargets!);
        Assert.Equal(3, ProjectTeamPresetRules.Resolve(settings, "design", "standard")!.MaxRounds);
        var roundTrip = JsonSerializer.Deserialize<FactorySettings>(JsonSerializer.Serialize(settings))!;
        roundTrip.Validate();
        Assert.Equal(1, ProjectTeamPresetRules.Resolve(roundTrip, "design")!.MaxRounds);
    }

    [Fact]
    public void RejectsCyclesMissingParentsWrongActivitiesAndInvalidEffectiveRoles()
    {
        var basis = FactorySettings.Default();
        void Invalid(ProjectTeamPreset[] presets) => Assert.Throws<DomainException>(() =>
            (basis with { ProjectTeamPresets = presets }).Validate());
        Invalid([Root() with { BaseId = "child" }, new("child", "Child", "design", "standard", new())]);
        Invalid([Root() with { BaseId = "missing" }]);
        Invalid([Root(), new("child", "Child", "code", "standard", new())]);
        Invalid([Root(), new("child", "Child", "design", "standard", new(ProjectManagerRoleId: "missing"))]);
        Invalid([Root(), new("child", "Child", "design", "standard", new(ClearReviewerAverage: true))]);
        Assert.Throws<DomainException>(() => (basis with { ProjectTeamPresets = [Root()],
            ProjectTeamDefaults = new() { ["code"] = "standard" } }).Validate());
    }

    [Fact]
    public async Task ProjectSelectionOverridesDefaultAndRunsKeepTheirLineup()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with { ProjectTeamPresets = [Root(),
            new("fast", "Fast", "design", "standard", new(MaxRounds: 1))],
            ProjectTeamDefaults = new() { ["design"] = "standard" } }, settings.Revision, default);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var selections = new ProjectTeamAssignments(store, factory);
        var workflow = new ProjectWorkflow(store, factory, null!);
        var selected = await selections.Get(project.Value.Id, default);
        Assert.Equal(0, selected.Revision);
        selected = await selections.Save(project.Value.Id, selected.Revision, new(new() { ["design"] = "fast" }), default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => selections.Save(project.Value.Id, 0, new(new()), default));
        await Assert.ThrowsAsync<DomainException>(() => selections.Save(project.Value.Id, selected.Revision,
            new(new() { ["code"] = "fast" }), default));
        Assert.Equal(1, (await workflow.Plan(default, project.Value.Id)).Single(p => p.Kind == "design").MaxRounds);
        Assert.Equal(3, (await workflow.Plan(default)).Single(p => p.Kind == "design").MaxRounds);
        var run = await workflow.Start(project.Value.Id, project.Revision, "design", null, default);
        await selections.Save(project.Value.Id, selected.Revision, new(new()), default);
        Assert.Equal(1, (await workflow.Get(run.Value.Id, default)).Value.Lineup.MaxRounds);
        Assert.Equal(3, (await workflow.Plan(default, project.Value.Id)).Single(p => p.Kind == "design").MaxRounds);
    }
}
