using System.Text.Json.Serialization;
using Factory.Domains;

namespace Factory.Business;

public sealed record AutopilotSession(Guid ProjectId, string Status, int Repairs, int MaxRepairs,
    Guid? Lease, DateTimeOffset? LeaseUntil, string? Message, DateTimeOffset? StartedAt = null,
    int MaxAiCalls = 100, bool AutoApproveDesign = true, bool AutoApproveScaffold = true,
    bool UseTeamWorkflow = false, bool AutoApplyTeamWork = true, string ChoiceMode = "off")
{
    [JsonPropertyName("useEditorial"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LegacyUse { get => null; init { if (value.HasValue) UseTeamWorkflow = value.Value; } }
    [JsonPropertyName("autoApplyEditorial"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LegacyApply { get => null; init { if (value.HasValue) AutoApplyTeamWork = value.Value; } }
}
public sealed record AutopilotPlanStep(string Task, string[] Roles, int Rounds, int Calls);

public sealed record AutopilotOptions([property: JsonRequired] int MaxRepairs, [property: JsonRequired] int MaxAiCalls,
    [property: JsonRequired] bool AutoApproveDesign, [property: JsonRequired] bool AutoApproveScaffold,
    [property: JsonRequired] bool AutoApplyTeamWork, [property: JsonRequired] string ChoiceMode)
{
    public static AutopilotOptions Default => new(2, 100, true, true, true, "off");

    public void Validate()
    {
        if (MaxRepairs is < 0 or > 5) throw new DomainException("Choose between zero and five repairs.");
        if (MaxAiCalls is < 1 or > 1000) throw new DomainException("Choose between one and 1000 AI calls.");
        if (ChoiceMode is not ("off" or "before-apply" or "loop"))
            throw new DomainException("Invalid project choice mode.");
    }
}

public sealed class Autopilot(IDocumentStore store, FactoryService factory, VerificationQueue queue, ProjectWorkflow? work = null)
{
    public Task<Stored<AutopilotSession>?> Get(Guid id, CancellationToken ct) =>
        store.Get<AutopilotSession>("autopilot", id.ToString(), ct);

    public async Task<Stored<AutopilotOptions>> Preferences(Guid id, CancellationToken ct)
    {
        await factory.Project(id, ct);
        return await store.Get<AutopilotOptions>("autopilot-preferences", id.ToString(), ct)
            ?? new(AutopilotOptions.Default, 0);
    }

    public async Task<Stored<AutopilotOptions>> SavePreferences(Guid id, AutopilotOptions value, long revision, CancellationToken ct)
    {
        await factory.Project(id, ct);
        if (value is null || revision < 0) throw new DomainException("Invalid autopilot preferences.");
        value.Validate();
        var next = await store.Save("autopilot-preferences", id.ToString(), value, revision, ct);
        return new(value, next);
    }

    public async Task<AutopilotSession> StartWithPreferences(Guid id, CancellationToken ct)
    {
        var options = (await Preferences(id, ct)).Value;
        return await Start(id, options.MaxRepairs, ct, options.MaxAiCalls, options.AutoApproveDesign,
            options.AutoApproveScaffold, true, options.AutoApplyTeamWork, options.ChoiceMode);
    }

    public async Task<AutopilotSession> Start(Guid id, int maxRepairs, CancellationToken ct, int maxAiCalls = 100,
        bool autoApproveDesign = true, bool autoApproveScaffold = true, bool useTeamWorkflow = false, bool autoApplyTeamWork = true,
        string choiceMode = "off")
    {
        if (choiceMode is not ("off" or "before-apply" or "loop") || (!useTeamWorkflow && choiceMode != "off"))
            throw new DomainException("Project choices require the project team workflow.");
        new AutopilotOptions(maxRepairs, maxAiCalls, autoApproveDesign, autoApproveScaffold, autoApplyTeamWork, choiceMode).Validate();
        var project = await factory.Project(id, ct);
        if (project.Value.Stage == ProjectStage.Reviewed) throw new DomainException("This project is already reviewed.");
        var current = await Get(id, ct);
        if (current?.Value.Status is "running" or "waiting") throw new DomainException("Autopilot is already active.");
        var session = new AutopilotSession(id, "running", 0, maxRepairs, null, null, null,
            DateTimeOffset.UtcNow, maxAiCalls, autoApproveDesign, autoApproveScaffold, useTeamWorkflow, autoApplyTeamWork, choiceMode);
        await store.Save("autopilot", id.ToString(), session, current?.Revision ?? 0, ct);
        return session;
    }

    public async Task<AutopilotSession> Stop(Guid id, CancellationToken ct)
    {
        var current = await Get(id, ct) ?? throw new KeyNotFoundException();
        var stopped = current.Value with { Status = "stopped", Message = "Stopped by the user.", Lease = null, LeaseUntil = null };
        await store.Save("autopilot", id.ToString(), stopped, current.Revision, ct);
        return stopped;
    }

    public async Task<AutopilotSession> Resume(Guid id, CancellationToken ct)
    {
        var current = await Get(id, ct) ?? throw new KeyNotFoundException();
        if (current.Value.Status is not ("failed" or "stopped" or "waiting"))
            throw new DomainException("Only a stopped or failed autopilot can resume.");
        if ((await factory.Project(id, ct)).Value.Stage == ProjectStage.Reviewed)
            throw new DomainException("This project is already reviewed.");
        var resumed = current.Value with { Status = "running", Message = null, Lease = null, LeaseUntil = null };
        await store.Save("autopilot", id.ToString(), resumed, current.Revision, ct);
        return resumed;
    }

    public async Task<AutopilotPlanStep[]> Plan(Guid id, CancellationToken ct)
    {
        await factory.Project(id, ct);
        var settings = (await factory.Settings(ct)).Value;
        return new[] { "brainstorm", "analysis", "test-design", "implementation", "review" }.Select(task =>
        {
            var (roles, rounds) = SquadExecution.Plan(settings, task);
            return new AutopilotPlanStep(task, roles.Select(r => r.Id).ToArray(), rounds, Math.Max(1, roles.Length) * rounds);
        }).ToArray();
    }

    private async Task EnsureBudget(AutopilotSession session, CancellationToken ct, params string[] tasks)
    {
        if (session.StartedAt is null || tasks.Length == 0) return;
        var settings = (await factory.Settings(ct)).Value;
        var completed = (await store.List<AiCheckpoint>("ai-checkpoint", ct))
            .Count(x => x.Value.ProjectId == session.ProjectId && x.Value.CompletedAt >= session.StartedAt);
        completed += (await store.List<ProjectWorkRun>("editorial-run", ct)).Select(x => x.Value)
            .Where(x => x.ProjectId == session.ProjectId && x.CreatedAt >= session.StartedAt).Sum(x => x.Calls);
        var required = tasks.Sum(task =>
        {
            var (roles, rounds) = SquadExecution.Plan(settings, task);
            return Math.Max(1, roles.Length) * rounds;
        });
        if (completed + required > session.MaxAiCalls)
            throw new DomainException("The AI call budget was reached. Start a new session with a larger budget.");
    }

    private async Task<AutopilotSession> ProjectWorkStep(AutopilotSession session, Stored<SoftwareProject> project,
        string kind, CancellationToken ct, string? featureId = null)
    {
        if (work is null) throw new DomainException("The work engine is unavailable.");
        var runs = await work.Runs(session.ProjectId, ct);
        var run = runs.FirstOrDefault(x => x.Value.BaseRevision == project.Revision && x.Value.Kind == kind &&
            x.Value.FeatureId == featureId && x.Value.PilotStartedAt == session.StartedAt && x.Value.Phase is not ("cancelled" or "applied"));
        run ??= await work.Start(session.ProjectId, project.Revision, kind, featureId, ct, session.StartedAt, session.ChoiceMode);
        if (run.Value.Phase == "awaiting-choice")
            return session with { Status = "waiting", Message = "Answer the project choices in work run " + run.Value.Id + ", then resume." };
        if (run.Value.Phase == "awaiting-research")
            return session with { Status = "waiting", Message = "Resolve the research request in work run " + run.Value.Id + ", then resume." };
        if (run.Value.Phase == "awaiting-approval")
        {
            if (!session.AutoApplyTeamWork)
                return session with { Status = "waiting", Message = "Review and apply work run " + run.Value.Id + ", then resume." };
            await work.Apply(run.Value.Id, run.Revision, ct);
        }
        else if (run.Value.Phase is "brainstorm" or "consult" or "create" or "review" or "decide" or "acceptance-review" or "acceptance-decide")
        {
            var completed = (await store.List<AiCheckpoint>("ai-checkpoint", ct))
                .Count(x => x.Value.ProjectId == session.ProjectId && x.Value.CompletedAt >= session.StartedAt);
            completed += runs.Where(x => x.Value.PilotStartedAt == session.StartedAt).Sum(x => x.Value.Calls);
            if (completed >= session.MaxAiCalls) throw new DomainException("The AI call budget was reached. Start a new session with a larger budget.");
            await work.Step(run.Value.Id, run.Revision, ct, session.Lease);
        }
        else throw new DomainException("The work run exhausted its rounds. Cancel it or adjust the work profile before retrying.");
        return session;
    }

    public async Task Tick(CancellationToken stoppingToken)
    {
        foreach (var item in await store.List<AutopilotSession>("autopilot", stoppingToken))
        {
            var session = item.Value;
            if (session.Status != "running" || session.LeaseUntil > DateTimeOffset.UtcNow) continue;
            var claimed = session with { Lease = Guid.NewGuid(), LeaseUntil = DateTimeOffset.UtcNow.AddHours(1) };
            long revision;
            try { revision = await store.Save("autopilot", session.ProjectId.ToString(), claimed, item.Revision, stoppingToken); }
            catch (ConcurrencyException) { continue; }
            await using var interruption = new OperationInterruption(stoppingToken, async token =>
            {
                var current = await Get(session.ProjectId, token);
                return current?.Value.Status != "running" || current.Value.Lease != claimed.Lease;
            });
            var ct = interruption.Token;
            var next = claimed;
            try
            {
                var project = await factory.Project(session.ProjectId, ct);
                var p = project.Value;
                string? featureId = null;
                string? workKind = p.Stage switch
                {
                    ProjectStage.Draft => "design", ProjectStage.DesignApproved => "scaffold",
                    ProjectStage.GreenVerified => "review", _ => null
                };
                if (session.UseTeamWorkflow && p.Stage is ProjectStage.ScriptApproved or ProjectStage.TestsReady or
                    ProjectStage.RedVerified or ProjectStage.CodeReady)
                {
                    var kind = p.Stage is ProjectStage.ScriptApproved or ProjectStage.TestsReady ? "tests" : "code";
                    var applied = (await work!.Runs(p.Id, ct)).Where(r => r.Value.Kind == kind &&
                        r.Value.PilotStartedAt == session.StartedAt && r.Value.Phase == "applied")
                        .Select(r => r.Value.FeatureId).ToHashSet(StringComparer.Ordinal);
                    featureId = FeaturePlanner.Plan(p.Features).FirstOrDefault(f => !applied.Contains(f.Id))?.Id;
                    if (featureId is not null) workKind = kind;
                }
                if (session.UseTeamWorkflow && workKind is not null)
                    next = await ProjectWorkStep(claimed, project, workKind, ct, featureId);
                else switch (p.Stage)
                {
                    case ProjectStage.Draft:
                    case ProjectStage.DesignApproved:
                    case ProjectStage.ScriptApproved:
                    case ProjectStage.RedVerified:
                    case ProjectStage.GreenVerified:
                        await EnsureBudget(session, ct, p.Stage switch
                        {
                            ProjectStage.Draft => ["brainstorm", "analysis"],
                            ProjectStage.ScriptApproved => ["test-design"],
                            ProjectStage.RedVerified => ["implementation"],
                            ProjectStage.GreenVerified => ["review"],
                            _ => []
                        });
                        await factory.Advance(p.Id, project.Revision, ct);
                        break;
                    case ProjectStage.DesignReady:
                        if (!session.AutoApproveDesign)
                        { next = next with { Status = "waiting", Message = "Approve the design, then resume." }; break; }
                        await factory.Change(p.Id, project.Revision, x => x.ApproveDesign(), ct);
                        break;
                    case ProjectStage.ScriptReady:
                        if (!session.AutoApproveScaffold)
                        { next = next with { Status = "waiting", Message = "Approve the scaffold, then resume." }; break; }
                        await factory.Change(p.Id, project.Revision, x => x.ApproveScript(), ct);
                        break;
                    case ProjectStage.TestsReady:
                    case ProjectStage.CodeReady:
                        var jobs = (await queue.ForProject(p.Id, ct)).Where(j => j.ProjectRevision == project.Revision).ToArray();
                        if (jobs.Any(j => j.Status is "pending" or "running")) break;
                        if (jobs.Any(j => j.Status == "error"))
                            throw new DomainException("Verification infrastructure failed. Check the worker and retry verification.");
                        if (jobs.Any(j => j.Status == "failed"))
                        {
                            if (session.Repairs >= session.MaxRepairs)
                                throw new DomainException("The automatic repair limit was reached.");
                            await EnsureBudget(session, ct, p.Stage == ProjectStage.TestsReady ? "test-design" : "implementation");
                            await factory.Repair(p.Id, project.Revision, ct);
                            next = next with { Repairs = session.Repairs + 1 };
                        }
                        else await queue.Enqueue(p.Id, project.Revision, ct);
                        break;
                    case ProjectStage.Reviewed:
                        next = next with { Status = "completed", Message = "Review completed." };
                        break;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested && !stoppingToken.IsCancellationRequested) { }
            catch (ConcurrencyException) { }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                next = next with { Status = "failed", Message = ex is DomainException ? ex.Message : "Autopilot step failed. Check server configuration." };
            }
            if (ct.IsCancellationRequested && !stoppingToken.IsCancellationRequested)
            {
                // Release only our unchanged claim if the state monitor failed.
                // A stop or resume changes the revision, so its state wins.
                try { await store.Save("autopilot", session.ProjectId.ToString(),
                    claimed with { Lease = null, LeaseUntil = null }, revision, stoppingToken); }
                catch (ConcurrencyException) { }
                continue;
            }
            next = next with { Lease = null, LeaseUntil = null };
            try { await store.Save("autopilot", session.ProjectId.ToString(), next, revision, ct); }
            catch (ConcurrencyException) { }
        }
    }
}
