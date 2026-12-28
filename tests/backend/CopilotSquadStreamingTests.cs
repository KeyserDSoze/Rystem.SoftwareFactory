using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotSquadStreamingTests
{
    private sealed class Router : IAiRouter, IStreamingToolAiRouter
    {
        public List<string> Drafts { get; } = [];
        public string? FinalTarget { get; private set; }
        public string? FinalInput { get; private set; }
        public bool FailDraft { get; set; }
        public CancellationTokenSource? CancelOnDraft { get; set; }
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Drafts.Add(settings.Routes[task][0].IntegrationId + ":" + instruction);
            if (FailDraft) throw new InvalidOperationException("Draft failed.");
            CancelOnDraft?.Cancel();
            return Task.FromResult("draft-" + Drafts.Count);
        }
        public async IAsyncEnumerable<AiStreamPart> StreamWithTools(FactorySettings settings, string task,
            AiChatMessage[] messages, AiToolDefinition[] tools, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            FinalTarget = settings.Routes[task][0].IntegrationId;
            FinalInput = string.Join("\n", messages.Select(m => m.Content));
            yield return new("final");
            yield return new(null, new("final", []));
        }
    }

    [Fact]
    public async Task ConfiguredRolesAndRoundsPrepareTheFinalStreamingRole()
    {
        var store = new MemoryDocumentStore(); var router = new Router();
        var factory = new FactoryService(store, router, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with
        {
            Integrations = [new("draft", "https://api.example.com", "draft", "key"),
                new("final", "https://api.example.com", "final", "key", NativeTools: true, StreamingTools: true)],
            Routes = new() { ["copilot"] = [new("draft")] },
            Roles = [new("analyst", "Analyze", "copilot", [new("draft")]),
                new("manager", "Decide", "copilot", [new("final")])],
            Squads = [new("team", "copilot", ["analyst", "manager"], 2)]
        }, settings.Revision, default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), router);
        Assert.True(await copilot.CanStream(default));
        var events = new List<CopilotStreamEvent>();
        await foreach (var e in copilot.StreamTurn(new("projects", null, null), null, "Help", default)) events.Add(e);
        Assert.Equal(3, router.Drafts.Count);
        Assert.StartsWith("draft:", router.Drafts[0]);
        Assert.StartsWith("final:", router.Drafts[1]);
        Assert.StartsWith("draft:", router.Drafts[2]);
        Assert.Equal("final", router.FinalTarget);
        Assert.Contains("draft-3", router.FinalInput);
        Assert.Contains("Decide", router.FinalInput);
        Assert.Equal("final", string.Concat(events.Where(e => e.Kind == "delta").Select(e => e.Text)));
        Assert.Equal("final", Assert.Single(events, e => e.Kind == "complete").Session!.Value.Messages.Last().Text);
    }

    [Fact]
    public async Task FinalRoleMustSupportStreamingAndFailedDraftIsNotSaved()
    {
        var store = new MemoryDocumentStore(); var router = new Router { FailDraft = true };
        var factory = new FactoryService(store, router, null!);
        var settings = await factory.Settings(default);
        var configured = settings.Value with
        {
            Integrations = [new("stream", "https://api.example.com", "stream", "key", NativeTools: true, StreamingTools: true),
                new("plain", "https://api.example.com", "plain", "key")],
            Routes = new() { ["analysis"] = [new("stream")] },
            Roles = [new("first", "Analyze", "copilot"), new("last", "Decide", "copilot", [new("plain")])],
            Squads = [new("team", "copilot", ["first", "last"])]
        };
        var saved = await factory.SaveSettings(configured, settings.Revision, default);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), router);
        Assert.False(await copilot.CanStream(default));
        await factory.SaveSettings(configured with
        {
            Roles = [new("first", "Analyze", "copilot"), new("last", "Decide", "copilot")]
        }, saved.Revision, default);
        Assert.True(await copilot.CanStream(default));
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var _ in copilot.StreamTurn(new("projects", null, null), null, "Help", default)) { }
        });
        Assert.StartsWith("stream:", Assert.Single(router.Drafts));
        Assert.Null(router.FinalTarget);
        Assert.Empty(await store.List<CopilotSession>("copilot-session", default));
        using var cancellation = new CancellationTokenSource();
        router.FailDraft = false;
        router.CancelOnDraft = cancellation;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in copilot.StreamTurn(new("projects", null, null), null, "Help", cancellation.Token)) { }
        });
        Assert.Null(router.FinalTarget);
        Assert.Empty(await store.List<CopilotSession>("copilot-session", default));
    }
}
