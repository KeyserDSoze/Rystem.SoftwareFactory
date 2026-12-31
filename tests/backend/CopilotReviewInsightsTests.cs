using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class CopilotReviewInsightsTests
{
    private sealed class Router : IAiRouter
    {
        private int calls;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            calls++;
            return Task.FromResult(calls == 1
                ? """{"tool":"propose_project_decision","args":{"topic":"Storage","decision":"open","reason":"Review retention with the team."}}"""
                : """{"answer":"Review the decision."}""");
        }
    }
    private static JsonElement Args(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static async Task<(MemoryDocumentStore Store, FactoryService Factory, ProjectWorkflow Work, Copilot Copilot, Guid Project)> Setup()
    {
        var store = new MemoryDocumentStore(); var ai = new Router();
        var factory = new FactoryService(store, ai, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with {
            ProjectTeamPresets = [new("careful", "Careful", "design", null,
                new(CreatorRoleId: "functional-analyst", ReviewerRoleIds: ["reviewer"],
                    ProjectManagerRoleId: "project-manager", MaxRounds: 3, MinimumScore: 8,
                    CriteriaTargets: new() { ["security"] = 9 }, MinimumReviewerAverage: 7, MinimumReviewerVotes: 1,
                    Acceptance: new(["reviewer"], "project-manager", 2, 8, new() { ["coverage"] = 8 })))],
            ProjectTeamDefaults = new() { ["design"] = "careful" }
        }, settings.Revision, default);
        var project = (await factory.Create("App", "Brief", null, ["dotnet"], default)).Value.Id;
        var work = new ProjectWorkflow(store, factory, ai);
        var queue = new VerificationQueue(store, factory);
        return (store, factory, work, new(store, factory, queue, new Autopilot(store, factory, queue), ai, work), project);
    }

    [Fact]
    public async Task EvaluationReaderResolvesProjectPolicyAndAcceptance()
    {
        var (_, _, _, copilot, project) = await Setup();
        var data = Args(await copilot.ReadTool("project_evaluation_criteria", project, Args("""{"kind":"design"}"""), default));
        var policy = Assert.Single(data.GetProperty("policies").EnumerateArray());
        Assert.Equal("careful", policy.GetProperty("effectivePresetId").GetString());
        Assert.Equal(9, policy.GetProperty("review").GetProperty("criteriaTargets").GetProperty("security").GetDouble());
        Assert.Equal("project-manager", policy.GetProperty("review").GetProperty("projectManagerId").GetString());
        Assert.Equal(8, policy.GetProperty("acceptance").GetProperty("criteriaTargets").GetProperty("coverage").GetDouble());
        await Assert.ThrowsAsync<DomainException>(() =>
            copilot.ReadTool("project_evaluation_criteria", project, Args("""{"kind":"bad"}"""), default));
    }

    [Fact]
    public async Task ManagerReaderShowsVerdictsAndActionsForTheSelectedProjectOnly()
    {
        var (store, factory, work, copilot, project) = await Setup();
        var settings = (await factory.Settings(default)).Value;
        var creator = settings.Roles.Single(r => r.Id == "functional-analyst");
        var reviewer = settings.Roles.Single(r => r.Id == "reviewer");
        var manager = settings.Roles.Single(r => r.Id == "project-manager");
        var decision = new WorkDecision("revise", 6, "Needs a retention rule",
            [new(0, "accept", "Risk confirmed", "Add retention")]);
        var version = new WorkVersion(1, "private candidate", [new("reviewer", [new("major", "evidence", "fix")], 6,
            new() { ["security"] = 6 })], decision);
        var run = new ProjectWorkRun(Guid.NewGuid(), project, 1, "design", null, new(creator, [reviewer], manager, 3, 8),
            "revise", 1, 0, [version], 2, DateTimeOffset.UtcNow, [], []);
        await store.Save("editorial-run", run.Id.ToString(), run, 0, default);
        var list = Args(await copilot.ReadTool("project_manager_decisions", project, Args("{}"), default));
        Assert.Equal("revise", Assert.Single(list.GetProperty("decisions").EnumerateArray()).GetProperty("verdict").GetString());
        var detail = Args(await copilot.ReadTool("project_manager_decisions", project,
            Args($$"""{"runId":"{{run.Id}}","round":1}"""), default));
        Assert.Equal("Add retention", detail.GetProperty("actions")[0].GetProperty("fix").GetString());
        Assert.Equal(6, detail.GetProperty("reviewScores")[0].GetProperty("criteria").GetProperty("security").GetDouble());
        Assert.DoesNotContain("private candidate", detail.ToString());
        var note = await new ProjectDecisionNotes(store, factory).Propose(project, "Retention", "accepted", "Agreed by the team", default);
        await copilot.DecideProjectDecision(note.Id, false, false, default);
        Assert.Contains(await work.Memory(project, default), d => d.Id == note.Id);
        Assert.Equal("revise", (await work.Get(run.Id, default)).Value.Versions[0].Decision!.Verdict);
        await copilot.DecideProjectDecision(note.Id, true, false, default);
        Assert.DoesNotContain(await work.Memory(project, default), d => d.Id == note.Id);
        Assert.Equal("revise", (await work.Get(run.Id, default)).Value.Versions[0].Decision!.Verdict);
        var other = (await factory.Create("Other", "Brief", null, ["dotnet"], default)).Value.Id;
        await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("project_manager_decisions", other,
            Args($$"""{"runId":"{{run.Id}}","round":1}"""), default));
    }

    [Fact]
    public async Task DecisionProposalRequiresApprovalBeforeEnteringMemoryAndCanBeReverted()
    {
        var (_, _, work, copilot, project) = await Setup();
        var turn = await copilot.Turn(new("project", project, null), null, "Record an open storage decision", default);
        var id = turn.Value.Messages.Last().ProposalId!.Value;
        Assert.Empty(await work.Memory(project, default));
        await copilot.DecideProjectDecision(id, false, false, default);
        var note = Assert.Single(await work.Memory(project, default));
        Assert.Equal("Storage", note.Topic); Assert.Equal("open", note.Decision);
        await copilot.DecideProjectDecision(id, true, false, default);
        Assert.Empty(await work.Memory(project, default));
    }

    [Fact]
    public async Task PolicyPagesAndInvalidFiltersAreExplicit()
    {
        var (_, factory, _, copilot, project) = await Setup();
        var first = Args(await copilot.ReadTool("project_evaluation_criteria", project, Args("{}"), default));
        Assert.Equal("design", first.GetProperty("policies")[0].GetProperty("kind").GetString());
        Assert.Equal(1, first.GetProperty("nextOffset").GetInt32());
        var last = Args(await copilot.ReadTool("project_evaluation_criteria", project, Args("""{"offset":4}"""), default));
        Assert.Equal("review", last.GetProperty("policies")[0].GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, last.GetProperty("nextOffset").ValueKind);
        var settings = await factory.Settings(default);
        var preset = settings.Value.ProjectTeamPresets!.Single();
        await factory.SaveSettings(settings.Value with { ProjectTeamPresets = [preset with { Overrides = preset.Overrides with {
            CriteriaTargets = new() { ["a"] = 1, ["b"] = 2, ["c"] = 3, ["d"] = 4, ["e"] = 5 }
        } }] }, settings.Revision, default);
        var page = Args(await copilot.ReadTool("project_evaluation_criteria", project, Args("""{"kind":"design","criterionOffset":2}"""), default));
        Assert.Equal(4, page.GetProperty("nextCriterionOffset").GetInt32());
        Assert.Equal(3, page.GetProperty("policies")[0].GetProperty("review").GetProperty("criteriaTargets").GetProperty("c").GetDouble());
        var end = Args(await copilot.ReadTool("project_evaluation_criteria", project, Args("""{"kind":"design","criterionOffset":4}"""), default));
        Assert.Equal(JsonValueKind.Null, end.GetProperty("nextCriterionOffset").ValueKind);
        foreach (var input in new[] { """{"offset":-1}""", """{"kind":"design","offset":0}""", """{"extra":1}""", """{"criterionOffset":2}""" })
            await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("project_evaluation_criteria", project, Args(input), default));
        foreach (var input in new[] { """{"round":1}""", """{"runId":"bad"}""", """{"actionOffset":0}""", """{"offset":-1}""", """{"offset":0,"offset":1}""" })
            await Assert.ThrowsAsync<DomainException>(() => copilot.ReadTool("project_manager_decisions", project, Args(input), default));
    }

    [Fact]
    public async Task RejectionAndUndoNeverChangeWorkVerdictsOrOtherProjects()
    {
        var (store, factory, work, copilot, project) = await Setup();
        var other = (await factory.Create("Other", "Brief", null, ["dotnet"], default)).Value.Id;
        var notes = new ProjectDecisionNotes(store, factory);
        await Assert.ThrowsAsync<DomainException>(() => notes.Propose(project, "Topic", "approve", "Reason", default));
        var rejected = await notes.Propose(project, "Topic", "open", "Reason", default);
        await copilot.DecideProjectDecision(rejected.Id, false, true, default);
        Assert.Empty(await work.Memory(project, default));
        var accepted = await notes.Propose(project, "Topic", "accepted", "Reason", default);
        await copilot.DecideProjectDecision(accepted.Id, false, false, default);
        Assert.Single(await work.Memory(project, default));
        Assert.Empty(await work.Memory(other, default));
        await Assert.ThrowsAsync<DomainException>(() => copilot.DecideProjectDecision(accepted.Id, false, false, default));
        await copilot.DecideProjectDecision(accepted.Id, true, false, default);
        Assert.Empty(await work.Memory(project, default));
        Assert.Equal("reverted", (await notes.List(project, default)).Single(p => p.Id == accepted.Id).Status);
    }

    [Fact]
    public async Task McpAdvertisesReadOnlyReviewToolsWithProjectScope()
    {
        var (_, _, _, copilot, project) = await Setup();
        var gateway = new McpGateway(copilot);
        var list = await gateway.Handle(Args("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}"""), default);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(list.Body));
        var tools = doc.RootElement.GetProperty("result").GetProperty("tools").EnumerateArray().ToArray();
        foreach (var name in new[] { "project_evaluation_criteria", "project_manager_decisions" })
        {
            var tool = tools.Single(t => t.GetProperty("name").GetString() == name);
            Assert.Contains(tool.GetProperty("inputSchema").GetProperty("required").EnumerateArray(),
                x => x.GetString() == "projectId");
        }
        Assert.DoesNotContain(tools, t => t.GetProperty("name").GetString() == "propose_project_decision");
        var call = JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 2, method = "tools/call",
            @params = new { name = "project_evaluation_criteria", arguments = new { projectId = project, kind = "design" } } });
        var result = await gateway.Handle(Args(call), default);
        using var response = JsonDocument.Parse(JsonSerializer.Serialize(result.Body));
        var payload = response.RootElement.GetProperty("result");
        Assert.False(payload.GetProperty("isError").GetBoolean());
        Assert.Contains("security", payload.GetProperty("content")[0].GetProperty("text").GetString());
    }

}
