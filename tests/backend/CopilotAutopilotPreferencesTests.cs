using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotAutopilotPreferencesTests
{
    private sealed class Router(params string[] replies) : IAiRouter
    {
        private int index;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
            => Task.FromResult(replies[index++]);
    }

    [Fact]
    public async Task PreferencesAreValidatedScopedAndUsedForNewSessions()
    {
        var store = new MemoryDocumentStore();
        var ai = new Router();
        var factory = new FactoryService(store, ai, null!);
        var project = (await factory.Create("App", "Brief", null, ["dotnet"], default)).Value.Id;
        var other = (await factory.Create("Other", "Brief", null, ["dotnet"], default)).Value.Id;
        var pilot = new Autopilot(store, factory, new VerificationQueue(store, factory));
        var initial = await pilot.Preferences(project, default);
        Assert.Equal(0, initial.Revision);
        var options = new AutopilotOptions(1, 25, false, true, false, "before-apply");
        var saved = await pilot.SavePreferences(project, options, 0, default);
        Assert.Equal(1, saved.Revision);
        Assert.Equal(AutopilotOptions.Default, (await pilot.Preferences(other, default)).Value);
        await Assert.ThrowsAsync<ConcurrencyException>(() => pilot.SavePreferences(project, options, 0, default));
        await Assert.ThrowsAsync<DomainException>(() => pilot.SavePreferences(project, options with { MaxAiCalls = 0 }, 1, default));
        await Assert.ThrowsAsync<DomainException>(() => pilot.SavePreferences(project, options with { ChoiceMode = "unknown" }, 1, default));
        var session = await pilot.StartWithPreferences(project, default);
        Assert.Equal(25, session.MaxAiCalls);
        Assert.True(session.UseTeamWorkflow);
        Assert.Equal("before-apply", session.ChoiceMode);
        await pilot.SavePreferences(project, options with { MaxAiCalls = 30 }, saved.Revision, default);
        Assert.Equal(25, (await pilot.Get(project, default))!.Value.MaxAiCalls);
    }

    [Fact]
    public async Task CopilotProposalRequiresApprovalAndUndoAndRejectsStaleEdits()
    {
        var store = new MemoryDocumentStore();
        var ai = new Router("""{"tool":"propose_autopilot_preferences","args":{"maxRepairs":1,"maxAiCalls":20,"autoApproveDesign":false,"autoApproveScaffold":true,"autoApplyTeamWork":false,"choiceMode":"loop"}}""",
            """{"tool":"propose_autopilot_preferences","args":{"maxRepairs":1,"maxAiCalls":20,"autoApproveDesign":false,"autoApproveScaffold":true,"autoApplyTeamWork":false,"choiceMode":"loop"}}""");
        var factory = new FactoryService(store, ai, null!);
        var project = (await factory.Create("App", "Brief", null, ["dotnet"], default)).Value.Id;
        var queue = new VerificationQueue(store, factory);
        var pilot = new Autopilot(store, factory, queue);
        var copilot = new Copilot(store, factory, queue, pilot, ai);
        var session = await copilot.Turn(new("project", project, null), null, "Change autopilot defaults", default);
        var proposal = session.Value.Messages.Last().ProposalId!.Value;
        Assert.Equal(AutopilotOptions.Default, (await pilot.Preferences(project, default)).Value);
        await copilot.DecideAutopilotPreferences(proposal, false, false, default);
        Assert.Equal("loop", (await pilot.Preferences(project, default)).Value.ChoiceMode);
        await copilot.DecideAutopilotPreferences(proposal, true, false, default);
        Assert.Equal(AutopilotOptions.Default, (await pilot.Preferences(project, default)).Value);
        var second = await copilot.Turn(new("project", project, null), null, "Change defaults", default);
        var secondId = second.Value.Messages.Last().ProposalId!.Value;
        var current = await pilot.Preferences(project, default);
        await pilot.SavePreferences(project, current.Value with { MaxRepairs = 3 }, current.Revision, default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => copilot.DecideAutopilotPreferences(secondId, false, false, default));
        await copilot.DecideAutopilotPreferences(secondId, false, true, default);
        Assert.Equal(3, (await pilot.Preferences(project, default)).Value.MaxRepairs);
    }

    [Fact]
    public async Task BatchCreationRollsBackWhenTheProposalRevisionIsStale()
    {
        var store = new MemoryDocumentStore();
        await store.Save("proposals", "p", "pending", 0, default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => store.SaveMany<object>("preferences", [
            new("project", AutopilotOptions.Default, 0), new("p", "applied", 2, "proposals")
        ], default));
        Assert.Null(await store.Get<AutopilotOptions>("preferences", "project", default));
        Assert.Equal("pending", (await store.Get<string>("proposals", "p", default))!.Value);
    }
}
