using Factory.Domains;

namespace Factory.Business;

public sealed record AutopilotSession(Guid ProjectId, string Status, int Repairs, int MaxRepairs,
    Guid? Lease, DateTimeOffset? LeaseUntil, string? Message);

public sealed class Autopilot(IDocumentStore store, FactoryService factory, VerificationQueue queue)
{
    public Task<Stored<AutopilotSession>?> Get(Guid id, CancellationToken ct) =>
        store.Get<AutopilotSession>("autopilot", id.ToString(), ct);

    public async Task<AutopilotSession> Start(Guid id, int maxRepairs, CancellationToken ct)
    {
        if (maxRepairs is < 0 or > 5) throw new DomainException("Choose between zero and five repairs.");
        var project = await factory.Project(id, ct);
        if (project.Value.Stage == ProjectStage.Reviewed) throw new DomainException("This project is already reviewed.");
        var current = await Get(id, ct);
        if (current?.Value.Status == "running") throw new DomainException("Autopilot is already running.");
        var session = new AutopilotSession(id, "running", 0, maxRepairs, null, null, null);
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

    public async Task Tick(CancellationToken ct)
    {
        foreach (var item in await store.List<AutopilotSession>("autopilot", ct))
        {
            var session = item.Value;
            if (session.Status != "running" || session.LeaseUntil > DateTimeOffset.UtcNow) continue;
            var claimed = session with { Lease = Guid.NewGuid(), LeaseUntil = DateTimeOffset.UtcNow.AddHours(1) };
            long revision;
            try { revision = await store.Save("autopilot", session.ProjectId.ToString(), claimed, item.Revision, ct); }
            catch (ConcurrencyException) { continue; }
            var next = claimed;
            try
            {
                var project = await factory.Project(session.ProjectId, ct);
                var p = project.Value;
                switch (p.Stage)
                {
                    case ProjectStage.Draft:
                    case ProjectStage.DesignApproved:
                    case ProjectStage.ScriptApproved:
                    case ProjectStage.RedVerified:
                    case ProjectStage.GreenVerified:
                        await factory.Advance(p.Id, project.Revision, ct);
                        break;
                    case ProjectStage.DesignReady:
                        await factory.Change(p.Id, project.Revision, x => x.ApproveDesign(), ct);
                        break;
                    case ProjectStage.ScriptReady:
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
            catch (ConcurrencyException) { }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                next = next with { Status = "failed", Message = ex is DomainException ? ex.Message : "Autopilot step failed. Check server configuration." };
            }
            next = next with { Lease = null, LeaseUntil = null };
            try { await store.Save("autopilot", session.ProjectId.ToString(), next, revision, ct); }
            catch (ConcurrencyException) { }
        }
    }
}
