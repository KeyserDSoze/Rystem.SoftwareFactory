using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotTests
{
    private sealed class ScriptedAi(params string[] replies) : IAiRouter
    {
        public int Calls { get; private set; }
        public List<string> Instructions { get; } = [];
        public List<string[]> Routes { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Instructions.Add(instruction);
            Routes.Add((settings.Routes.GetValueOrDefault(task) ?? []).Select(x => x.IntegrationId).ToArray());
            var index = Calls++;
            if (index >= replies.Length) throw new InvalidOperationException("Provider unavailable.");
            return Task.FromResult(replies[index]);
        }
    }

    [Fact]
    public async Task LegacyDisabledToolRemainsDisabled()
    {
        var store = new MemoryDocumentStore(); var ai = new ScriptedAi();
        var factory = new FactoryService(store, ai, new Replicas());
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with { CopilotDisabledTools = ["editorial_runs"] }, settings.Revision, default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        Assert.Contains("project_work_runs", (await copilot.Preferences(default)).Value.Disabled);
        Assert.DoesNotContain(await copilot.ReadTools(default), t => t.Id == "project_work_runs");
    }

    [Fact]
    public async Task InteractiveCopilotUsesRoleTargetsAndRounds()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi("draft", "final");
        var settings = FactorySettings.Default() with
        {
            Integrations = [new("model", "https://example.com", "model", "secret")],
            Roles = [new("advisor", "Advise", "copilot", [new("model")])],
            Squads = [new("advisors", "copilot", ["advisor"], 2)]
        };
        settings.Validate();
        var result = await new SquadExecution(store, ai).RunInteractive(settings, "copilot", "Return JSON", "Question", CancellationToken.None);
        Assert.Equal("final", result);
        Assert.Equal(2, ai.Calls);
        Assert.All(ai.Routes, route => Assert.Equal("model", Assert.Single(route)));
        Assert.All(ai.Instructions, instruction => Assert.Contains("Advise", instruction));
    }
    private sealed class Replicas : ISettingsReplica
    {
        public Task Export(string provider, string target, FactorySettings settings, CancellationToken ct) => throw new NotSupportedException();
        public Task<FactorySettings> Import(string provider, string target, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task ProposalNeedsApprovalAndCanBeUndone()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi("""
            {"tool":"propose_design","args":{"features":[{"id":"stock","name":"Stock","description":"Track stock",
            "children":[],"acceptanceCriteria":["Stock is listed"],"flows":[{"id":"list","description":"List stock",
            "featureIds":["stock"],"steps":["Open stock"],"expected":"Items appear"}]}]}}
            """);
        var factory = new FactoryService(store, ai, new Replicas());
        var queue = new VerificationQueue(store, factory);
        var pilot = new Autopilot(store, factory, queue);
        var copilot = new Copilot(store, factory, queue, pilot, ai);
        var ct = CancellationToken.None;
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        var turn = await copilot.Turn(new("project", project.Value.Id, null), null, "Propose stock features", ct);
        var proposal = Assert.Single(await copilot.Proposals(project.Value.Id, ct));
        Assert.Equal("pending", proposal.Status);
        Assert.Empty((await factory.Project(project.Value.Id, ct)).Value.Features);
        Assert.Equal(proposal.Id, turn.Value.Messages.Last().ProposalId);
        var applied = await copilot.Decide(proposal.Id, false, false, ct);
        Assert.Equal(ProjectStage.DesignReady, applied.Value.Stage);
        var undone = await copilot.Decide(proposal.Id, true, false, ct);
        Assert.Equal(ProjectStage.Draft, undone.Value.Stage);
        await Assert.ThrowsAsync<DomainException>(() => copilot.Decide(proposal.Id, false, false, ct));
    }

    [Fact]
    public async Task PlatformProposalRequiresApprovalAndCanBeUndone()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi("""{"tool":"propose_platforms","args":{"platforms":["dotnet","react"]}}""");
        var factory = new FactoryService(store, ai, new Replicas());
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        await copilot.Turn(new("project", project.Value.Id, null), null, "Add React", default);
        var proposal = Assert.Single(await copilot.Proposals(project.Value.Id, default));
        Assert.Equal(["dotnet", "react"], proposal.AfterPlatforms!);
        Assert.Equal(["dotnet"], (await factory.Project(project.Value.Id, default)).Value.Platforms);
        var applied = await copilot.Decide(proposal.Id, false, false, default);
        Assert.Equal(["dotnet", "react"], applied.Value.Platforms);
        var undone = await copilot.Decide(proposal.Id, true, false, default);
        Assert.Equal(["dotnet"], undone.Value.Platforms);
    }

    [Fact]
    public async Task RouteProposalPreservesOtherTasksAndRequiresApproval()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi("""{"tool":"propose_routes","args":{"routes":{"analysis":[{"integrationId":"model"}]}}}""");
        var factory = new FactoryService(store, ai, new Replicas());
        var settings = FactorySettings.Default() with {
            Integrations = [new("model", "https://example.com", "model", "secret")] };
        await factory.SaveSettings(settings, 0, default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        await copilot.Turn(new("settings", null, null), null, "Route analysis", default);
        var proposal = Assert.Single(await copilot.TeamProposals(default));
        Assert.Empty((await factory.Settings(default)).Value.Routes["analysis"]);
        Assert.NotNull(proposal.AfterRoutes);
        Assert.Equal("model", Assert.Single(proposal.AfterRoutes["analysis"]).IntegrationId);
        var applied = await copilot.DecideTeam(proposal.Id, false, false, default);
        Assert.Equal(FactorySettings.Tasks.Length, applied.Value.Routes.Count);
        Assert.Equal("model", Assert.Single(applied.Value.Routes["analysis"]).IntegrationId);
        Assert.Empty((await copilot.DecideTeam(proposal.Id, true, false, default)).Value.Routes["analysis"]);
    }

    [Fact]
    public async Task FeatureProposalPreservesOtherFeatures()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi("""
            {"tool":"propose_feature","args":{"feature":{"id":"stock","name":"Updated",
            "description":"Track stock","children":[],"acceptanceCriteria":["Listed"],
            "flows":[{"id":"list","description":"List","featureIds":["stock"],"steps":["Open"],"expected":"Listed"}]}}}
            """);
        var factory = new FactoryService(store, ai, new Replicas());
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        Feature Make(string id) => new(id, id, "Description", [], ["Works"], [new(id, "Flow", [id], ["Open"], "Works")]);
        project = await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign([Make("stock"), Make("orders")]), default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        await copilot.Turn(new("project", project.Value.Id, null), null, "Update stock", default);
        var proposal = Assert.Single(await copilot.Proposals(project.Value.Id, default));
        Assert.Equal("stock", (await factory.Project(project.Value.Id, default)).Value.Features[0].Name);
        var applied = await copilot.Decide(proposal.Id, false, false, default);
        Assert.Equal("Updated", applied.Value.Features[0].Name);
        Assert.Equal("orders", applied.Value.Features[1].Name);
    }

    [Fact]
    public async Task DisabledToolsCannotBeExecuted()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi("""{"tool":"list_projects","args":{}}""", """{"answer":"Unavailable."}""");
        var factory = new FactoryService(store, ai, new Replicas());
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var ct = CancellationToken.None;
        await copilot.SavePreferences(new(["list_projects"]), 0, ct);
        var session = await copilot.Turn(new("projects", null, null), null, "List projects", ct);
        Assert.Empty(session.Value.Messages.Last().Tools);
    }

    [Fact]
    public async Task SquadResumesFromCompletedCalls()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi("first", "second");
        var settings = FactorySettings.Default() with
        {
            Roles = [new("one", "First", "analysis"), new("two", "Second", "analysis")],
            Squads = [new("analysts", "analysis", ["one", "two"], 1)]
        };
        settings.Validate();
        var execution = new SquadExecution(store, ai);
        var id = Guid.NewGuid();
        var ct = CancellationToken.None;
        Assert.Equal("second", await execution.Run(settings, "analysis", "instruction", "input", id, 1, ct));
        Assert.Equal("second", await execution.Run(settings, "analysis", "instruction", "input", id, 1, ct));
        Assert.Equal(2, ai.Calls);
        Assert.Equal(2, (await execution.History(id, ct)).Length);
    }

    [Fact]
    public void SquadRejectsRolesFromOtherTasks()
    {
        var settings = FactorySettings.Default() with { Squads = [new("bad", "analysis", ["brainstormer"])] };
        Assert.Throws<DomainException>(settings.Validate);
    }

    [Fact]
    public async Task TeamProposalOnlyChangesSettingsAfterApproval()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi("""
            {"tool":"propose_team","args":{"squads":[{"id":"analysts","task":"analysis",
            "roleIds":["functional-analyst"],"rounds":2}]}}
            """);
        var factory = new FactoryService(store, ai, new Replicas());
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), ai);
        var ct = CancellationToken.None;
        await copilot.Turn(new("teams", null, null), null, "Create an analyst squad", ct);
        var proposal = Assert.Single(await copilot.TeamProposals(ct));
        Assert.Null((await factory.Settings(ct)).Value.Squads);
        var applied = await copilot.DecideTeam(proposal.Id, false, false, ct);
        Assert.Equal(2, Assert.Single(applied.Value.Squads!).Rounds);
        Assert.Null((await copilot.DecideTeam(proposal.Id, true, false, ct)).Value.Squads);
    }

    [Fact]
    public async Task AutopilotStopsAtApprovalAndResumesWithoutResettingLimits()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi("ideas", """
            {"features":[{"id":"stock","name":"Stock","description":"Track stock","children":[],
            "acceptanceCriteria":["Listed"],"flows":[{"id":"list","description":"List","featureIds":["stock"],
            "steps":["Open"],"expected":"Listed"}]}]}
            """);
        var factory = new FactoryService(store, ai, new Replicas());
        var queue = new VerificationQueue(store, factory);
        var pilot = new Autopilot(store, factory, queue);
        var ct = CancellationToken.None;
        var p = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        await pilot.Start(p.Value.Id, 2, ct, 20, false, false);
        await pilot.Tick(ct);
        await pilot.Tick(ct);
        Assert.Equal("waiting", (await pilot.Get(p.Value.Id, ct))!.Value.Status);
        p = await factory.Project(p.Value.Id, ct);
        await factory.Change(p.Value.Id, p.Revision, x => x.ApproveDesign(), ct);
        var resumed = await pilot.Resume(p.Value.Id, ct);
        Assert.Equal(20, resumed.MaxAiCalls);
        Assert.False(resumed.AutoApproveScaffold);
        await pilot.Tick(ct);
        await pilot.Tick(ct);
        Assert.Equal("waiting", (await pilot.Get(p.Value.Id, ct))!.Value.Status);
    }

    [Fact]
    public async Task AutopilotRejectsWorkBeyondCallBudget()
    {
        var store = new MemoryDocumentStore();
        var ai = new ScriptedAi();
        var factory = new FactoryService(store, ai, new Replicas());
        var queue = new VerificationQueue(store, factory);
        var pilot = new Autopilot(store, factory, queue);
        var ct = CancellationToken.None;
        var p = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        await pilot.Start(p.Value.Id, 2, ct, 1);
        await pilot.Tick(ct);
        Assert.Equal("failed", (await pilot.Get(p.Value.Id, ct))!.Value.Status);
        Assert.Equal(0, ai.Calls);
    }
}
