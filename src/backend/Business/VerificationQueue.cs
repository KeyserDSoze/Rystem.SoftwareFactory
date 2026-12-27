using Factory.Domains;

namespace Factory.Business;

public sealed record VerificationJob(Guid Id, Guid ProjectId, long ProjectRevision, string Phase,
    string Status, Guid? Lease, DateTimeOffset? LeaseUntil, string? Summary);

public sealed class VerificationQueue(IDocumentStore store, FactoryService factory)
{
    public async Task<VerificationJob> Enqueue(Guid projectId, long revision, CancellationToken ct)
    {
        var p = await factory.Project(projectId, ct);
        if (p.Revision != revision) throw new ConcurrencyException();
        var phase = p.Value.Stage switch
        {
            ProjectStage.TestsReady => "red",
            ProjectStage.CodeReady => "green",
            _ => throw new DomainException("Only a red or green test stage can be verified.")
        };
        var job = new VerificationJob(Guid.NewGuid(), projectId, revision, phase, "pending", null, null, null);
        await store.Save("job", job.Id.ToString(), job, 0, ct);
        return job;
    }

    public async Task<VerificationJob[]> ForProject(Guid id, CancellationToken ct) =>
        (await store.List<VerificationJob>("job", ct)).Select(j => j.Value).Where(j => j.ProjectId == id).ToArray();

    public async Task<VerificationJob?> Claim(CancellationToken ct, string[]? capabilities = null)
    {
        capabilities ??= ["dotnet", "react"];
        string[] supported = ["dotnet", "react", "ios", "android", "unreal", "blender"];
        if (capabilities.Length == 0 || capabilities.Any(p => !supported.Contains(p)))
            throw new DomainException("Choose supported worker capabilities.");
        var now = DateTimeOffset.UtcNow;
        foreach (var item in await store.List<VerificationJob>("job", ct))
        {
            var job = item.Value;
            if (job.Status != "pending" && !(job.Status == "running" && job.LeaseUntil < now)) continue;
            var project = await factory.Project(job.ProjectId, ct);
            if (project.Revision != job.ProjectRevision)
            {
                try { await store.Save("job", job.Id.ToString(), job with { Status = "stale" }, item.Revision, ct); }
                catch (ConcurrencyException) { }
                continue;
            }
            if (project.Value.Platforms.Any(p => !capabilities.Contains(p))) continue;
            var claimed = job with { Status = "running", Lease = Guid.NewGuid(), LeaseUntil = now.AddHours(5) };
            try
            {
                await store.Save("job", job.Id.ToString(), claimed, item.Revision, ct);
                return claimed;
            }
            catch (ConcurrencyException) { }
        }
        return null;
    }

    private async Task<Stored<VerificationJob>> Leased(Guid id, Guid lease, CancellationToken ct)
    {
        var item = await store.Get<VerificationJob>("job", id.ToString(), ct) ?? throw new KeyNotFoundException();
        if (item.Value.Status != "running" || item.Value.Lease != lease || item.Value.LeaseUntil < DateTimeOffset.UtcNow)
            throw new DomainException("The job lease is invalid or expired.");
        return item;
    }

    public async Task<byte[]> Archive(Guid id, Guid lease, CancellationToken ct)
    {
        var job = (await Leased(id, lease, ct)).Value;
        var project = await factory.Project(job.ProjectId, ct);
        if (project.Revision != job.ProjectRevision) throw new ConcurrencyException();
        return FactoryService.Archive(project.Value);
    }

    public async Task Complete(Guid id, Guid lease, bool expectedFailure, bool passed, string summary, CancellationToken ct,
        bool infrastructureError = false)
    {
        var item = await Leased(id, lease, ct);
        var job = item.Value;
        if (string.IsNullOrWhiteSpace(summary) || summary.Length > 30000) throw new DomainException("A bounded test summary is required.");
        var successful = !infrastructureError && (job.Phase == "red" ? expectedFailure && !passed : passed);
        if (successful)
            await factory.Change(job.ProjectId, job.ProjectRevision,
                p => job.Phase == "red" ? p.RecordRed(true, summary) : p.RecordGreen(true, summary), ct);
        await store.Save("job", id.ToString(), job with
        {
            Status = infrastructureError ? "error" : successful ? "succeeded" : "failed",
            Summary = summary, Lease = null, LeaseUntil = null
        }, item.Revision, ct);
    }
}
