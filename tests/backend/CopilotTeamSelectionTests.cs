using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotTeamSelectionTests
{
    private sealed class Router(params string[] replies) : IAiRouter
    {
        private int index;
        public List<string> Inputs { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Inputs.Add(input);
            return Task.FromResult(replies[index++]);
        }
    }

    private static async Task<(MemoryDocumentStore Store, FactoryService Factory, Stored<SoftwareProject> Project)> Setup()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with
        {
            ProjectTeamPresets = [new("standard", "Standard", "design", null,
                new(CreatorRoleId: "functional-analyst", ReviewerRoleIds: ["reviewer"],
                    ProjectManagerRoleId: "project-manager", MaxRounds: 3, MinimumScore: 8)),
                new("fast", "Fast", "design", "standard", new(MaxRounds: 1))],
            ProjectTeamDefaults = new() { ["design"] = "standard" }
        }, settings.Revision, default);
        return (store, factory, await factory.Create("App", "Brief", null, ["dotnet"], default));
    }

    [Fact]
    public async Task SelectionIsReviewedAppliedAndUndoneWithoutChangingGlobalSettings()
    {
        var (store, factory, project) = await Setup();
        var ai = new Router("""{"tool":"project_team_selection","args":{}}""",
            """{"tool":"propose_project_team","args":{"presetIds":{"design":"fast"}}}""");
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var teams = new ProjectTeamAssignments(store, factory);
        var settings = await factory.Settings(default);
        var turn = await copilot.Turn(new("project", project.Value.Id, null), null, "Use fast design", default);
        Assert.Contains("standard", ai.Inputs[1]); Assert.Contains("fast", ai.Inputs[1]);
        var id = turn.Value.Messages.Last().ProposalId!.Value;
        Assert.Empty((await teams.Get(project.Value.Id, default)).Value.PresetIds);
        var proposal = Assert.Single(await copilot.TeamSelectionProposals(project.Value.Id, default));
        Assert.Equal("pending", proposal.Status);
        await copilot.DecideTeamSelection(id, false, false, default);
        Assert.Equal("fast", (await teams.Get(project.Value.Id, default)).Value.PresetIds["design"]);
        await copilot.DecideTeamSelection(id, true, false, default);
        Assert.Empty((await teams.Get(project.Value.Id, default)).Value.PresetIds);
        Assert.Equal(settings.Revision, (await factory.Settings(default)).Revision);
    }

    [Fact]
    public async Task InvalidAndStaleSelectionsCannotBeApplied()
    {
        var (store, factory, project) = await Setup();
        var ai = new Router("""{"tool":"propose_project_team","args":{"presetIds":{"code":"fast"}}}""",
            """{"answer":"Invalid selection"}""",
            """{"tool":"propose_project_team","args":{"presetIds":{"design":"fast"}}}""");
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var context = new CopilotContext("project", project.Value.Id, null);
        await copilot.Turn(context, null, "Invalid", default);
        Assert.Empty(await copilot.TeamSelectionProposals(project.Value.Id, default));
        var turn = await copilot.Turn(context, null, "Use fast", default);
        var id = turn.Value.Messages.Last().ProposalId!.Value;
        var teams = new ProjectTeamAssignments(store, factory);
        await teams.Save(project.Value.Id, 0, new(new() { ["design"] = "standard" }), default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => copilot.DecideTeamSelection(id, false, false, default));
        await copilot.DecideTeamSelection(id, false, true, default);
        Assert.Equal("standard", (await teams.Get(project.Value.Id, default)).Value.PresetIds["design"]);
    }

    [Fact]
    public async Task RemovedPresetCanBeReadAndCleared()
    {
        var (store, factory, project) = await Setup();
        var teams = new ProjectTeamAssignments(store, factory);
        await teams.Save(project.Value.Id, 0, new(new() { ["design"] = "fast" }), default);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with { ProjectTeamPresets = [settings.Value.ProjectTeamPresets![0]] },
            settings.Revision, default);
        var ai = new Router("""{"tool":"project_team_selection","args":{}}""",
            """{"tool":"propose_project_team","args":{"presetIds":{}}}""");
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var turn = await copilot.Turn(new("project", project.Value.Id, null), null, "Clear missing preset", default);
        Assert.Contains("fast", ai.Inputs[1]);
        await copilot.DecideTeamSelection(turn.Value.Messages.Last().ProposalId!.Value, false, false, default);
        Assert.Empty((await teams.Get(project.Value.Id, default)).Value.PresetIds);
    }

}
