using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotPresetCatalogTests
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

    private sealed class NativeRouter : IAiRouter, IToolAiRouter
    {
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
            => throw new NotSupportedException();

        public Task<AiToolReply> CompleteWithTools(FactorySettings settings, string task, AiChatMessage[] messages,
            AiToolDefinition[] tools, CancellationToken ct)
        {
            var tool = Assert.Single(tools, t => t.Name == "propose_team_presets");
            Assert.True(tool.Parameters.GetProperty("properties").TryGetProperty("defaults", out _));
            return Task.FromResult(new AiToolReply(null, [new("call", tool.Name, """{"defaults":{"design":"fast"}}""")]));
        }
    }

    private static async Task<(MemoryDocumentStore Store, FactoryService Factory)> Setup()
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
        return (store, factory);
    }

    [Fact]
    public async Task CatalogProposalPreservesOtherSettingsAndSupportsUndo()
    {
        var (store, factory) = await Setup();
        var ai = new Router("""{"tool":"team_preset_catalog","args":{}}""",
            """{"tool":"propose_team_presets","args":{"upsert":[{"id":"careful","name":"Careful","kind":"design","baseId":"standard","overrides":{"maxRounds":4}}],"defaults":{"design":"careful"}}}""");
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var before = await factory.Settings(default);
        var turn = await copilot.Turn(new("teams", null, null), null, "Add a careful preset", default);
        Assert.Contains("standard", ai.Inputs[1]); Assert.Contains("fast", ai.Inputs[1]);
        var id = turn.Value.Messages.Last().ProposalId!.Value;
        Assert.Equal(before.Revision, (await factory.Settings(default)).Revision);
        var preview = Assert.Single(await copilot.TeamProposals(default));
        Assert.Equal("careful", preview.AfterDefaults!["design"]);
        Assert.Contains(preview.AfterPresets!, p => p.Id == "careful");
        var applied = await copilot.DecideTeam(id, false, false, default);
        Assert.Equal(4, ProjectTeamPresetRules.Resolve(applied.Value, "design")!.MaxRounds);
        Assert.Equal(before.Value.Roles, applied.Value.Roles);
        var undone = await copilot.DecideTeam(id, true, false, default);
        Assert.Equal("standard", undone.Value.ProjectTeamDefaults!["design"]);
        Assert.DoesNotContain(undone.Value.ProjectTeamPresets!, p => p.Id == "careful");
    }

    [Fact]
    public async Task InvalidInheritanceAndConcurrentSettingsAreRejected()
    {
        var (store, factory) = await Setup();
        var ai = new Router("""{"tool":"propose_team_presets","args":{"removeIds":["standard"]}}""",
            """{"answer":"Invalid parent"}""",
            """{"tool":"propose_team_presets","args":{"defaults":{"design":"fast"}}}""");
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var context = new CopilotContext("settings", null, null);
        await copilot.Turn(context, null, "Remove parent", default);
        Assert.Empty(await copilot.TeamProposals(default));
        var turn = await copilot.Turn(context, null, "Set default", default);
        var id = turn.Value.Messages.Last().ProposalId!.Value;
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with { Language = "it" }, settings.Revision, default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => copilot.DecideTeam(id, false, false, default));
        await copilot.DecideTeam(id, false, true, default);
        Assert.Equal("standard", (await factory.Settings(default)).Value.ProjectTeamDefaults!["design"]);
    }

    [Fact]
    public async Task UnknownOverridesAreRejectedAndExplicitRemovalCanClearDefaults()
    {
        var (store, factory) = await Setup();
        var ai = new Router("""{"tool":"propose_team_presets","args":{"upsert":[{"id":"fast","name":"Fast","kind":"design","baseId":"standard","overrides":{"maxRond":1}}]}}""",
            """{"answer":"Invalid override"}""",
            """{"tool":"propose_team_presets","args":{"removeIds":["fast"],"defaults":{"design":null}}}""");
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var context = new CopilotContext("teams", null, null);
        await copilot.Turn(context, null, "Invalid", default);
        Assert.Empty(await copilot.TeamProposals(default));
        var turn = await copilot.Turn(context, null, "Remove fast and clear default", default);
        var applied = await copilot.DecideTeam(turn.Value.Messages.Last().ProposalId!.Value, false, false, default);
        Assert.DoesNotContain(applied.Value.ProjectTeamPresets!, p => p.Id == "fast");
        Assert.Empty(applied.Value.ProjectTeamDefaults!);
        Assert.Null(ProjectTeamPresetRules.Resolve(applied.Value, "design"));
    }


    [Fact]
    public async Task NativeToolProposesDefaultsWithoutApplyingThem()
    {
        var (store, factory) = await Setup();
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with
        {
            Integrations = [new("model", "https://api.example.com", "model", "secret", NativeTools: true)],
            Routes = new() { ["copilot"] = [new("model")] }
        }, settings.Revision, default);
        var ai = new NativeRouter(); var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var turn = await copilot.Turn(new("teams", null, null), null, "Use fast", default);
        Assert.NotNull(turn.Value.Messages.Last().ProposalId);
        Assert.Equal("standard", (await factory.Settings(default)).Value.ProjectTeamDefaults!["design"]);
        Assert.Equal("fast", Assert.Single(await copilot.TeamProposals(default)).AfterDefaults!["design"]);
    }


    [Fact]
    public async Task CatalogPagesSummariesAndReadsFullPresetById()
    {
        var (store, factory) = await Setup();
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with { ProjectTeamPresets = [
            .. settings.Value.ProjectTeamPresets!,
            .. Enumerable.Range(1, 13).Select(i => new ProjectTeamPreset("variant-" + i, "Variant " + i,
                "design", "standard", new(MaxRounds: 2))) ] }, settings.Revision, default);
        var ai = new Router("""{"tool":"team_preset_catalog","args":{"kind":"design","offset":12}}""",
            """{"tool":"team_preset_catalog","args":{"id":"fast"}}""", """{"answer":"Done"}""");
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var turn = await copilot.Turn(new("teams", null, null), null, "Inspect presets", default);
        Assert.Equal(["team_preset_catalog", "team_preset_catalog"], turn.Value.Messages.Last().Tools);
        Assert.Contains("variant-13", ai.Inputs[1]);
        Assert.Contains("maxRounds", ai.Inputs[2]);
    }

}
