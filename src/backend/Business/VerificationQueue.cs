using Factory.Domains;
using System.Security.Cryptography;

namespace Factory.Business;

public sealed record VerificationCheck(string Name, string Status, string Platform);
public sealed record FlowCoverage(string FlowId, string[] Checks);
public sealed record VerificationReport(string ArchiveSha256, VerificationCheck[] Checks, FlowCoverage[]? FlowCoverage = null);
public sealed record VerificationJob(Guid Id, Guid ProjectId, long ProjectRevision, string Phase,
    string Status, Guid? Lease, DateTimeOffset? LeaseUntil, string? Summary, Guid? WorkerId = null, VerificationReport? Report = null,
    string[]? Platforms = null);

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
        var job = new VerificationJob(Guid.NewGuid(), projectId, revision, phase, "pending", null, null, null, Platforms: [.. p.Value.Platforms]);
        await store.Save("job", job.Id.ToString(), job, 0, ct);
        return job;
    }

    public async Task<VerificationJob[]> ForProject(Guid id, CancellationToken ct) =>
        (await store.List<VerificationJob>("job", ct)).Select(j => j.Value).Where(j => j.ProjectId == id).ToArray();

    public async Task<VerificationJob?> Claim(CancellationToken ct, string[]? capabilities = null, Guid? workerId = null)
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
            var claimed = job with { Status = "running", Lease = Guid.NewGuid(), LeaseUntil = now.AddHours(5), WorkerId = workerId,
                Platforms = [.. project.Value.Platforms] };
            try
            {
                await store.Save("job", job.Id.ToString(), claimed, item.Revision, ct);
                return claimed;
            }
            catch (ConcurrencyException) { }
        }
        return null;
    }

    private async Task<Stored<VerificationJob>> Leased(Guid id, Guid lease, CancellationToken ct, Guid? workerId = null)
    {
        var item = await store.Get<VerificationJob>("job", id.ToString(), ct) ?? throw new KeyNotFoundException();
        if (item.Value.Status != "running" || item.Value.Lease != lease || item.Value.WorkerId != workerId || item.Value.LeaseUntil < DateTimeOffset.UtcNow)
            throw new DomainException("The job lease is invalid or expired.");
        return item;
    }

    public async Task<byte[]> Archive(Guid id, Guid lease, CancellationToken ct, Guid? workerId = null)
    {
        var job = (await Leased(id, lease, ct, workerId)).Value;
        var project = await factory.Project(job.ProjectId, ct);
        if (project.Revision != job.ProjectRevision) throw new ConcurrencyException();
        return FactoryService.Archive(project.Value);
    }

    public async Task Complete(Guid id, Guid lease, bool expectedFailure, bool passed, string summary, CancellationToken ct,
        bool infrastructureError = false, Guid? workerId = null, VerificationReport? report = null)
    {
        var item = await Leased(id, lease, ct, workerId);
        var job = item.Value;
        if (string.IsNullOrWhiteSpace(summary) || summary.Length > 30000) throw new DomainException("A bounded test summary is required.");
        if (workerId is not null && !infrastructureError)
        {
            if (report?.Checks is null || report.Checks.Length is < 1 or > 1000 ||
                report.Checks.Any(c => c is null || string.IsNullOrWhiteSpace(c.Name) || c.Name.Length > 500 ||
                    c.Status is not ("passed" or "failed" or "skipped") ||
                    c.Platform is not ("dotnet" or "react" or "ios" or "android" or "unreal" or "blender")))
                throw new DomainException("A bounded structured test report is required.");
            var project = await factory.Project(job.ProjectId, ct);
            if (project.Revision != job.ProjectRevision) throw new ConcurrencyException();
            var hash = Convert.ToHexStringLower(SHA256.HashData(FactoryService.Archive(project.Value)));
            if (!string.Equals(hash, report.ArchiveSha256, StringComparison.OrdinalIgnoreCase))
                throw new DomainException("The report does not match the project archive.");
            if (project.Value.Platforms.Any(p => !report.Checks.Any(c => c.Platform == p && c.Status != "skipped")) ||
                report.Checks.Any(c => !project.Value.Platforms.Contains(c.Platform)) ||
                (passed && expectedFailure) ||
                (passed && (!report.Checks.Any(c => c.Status == "passed") || report.Checks.Any(c => c.Status == "failed"))) ||
                (expectedFailure && !report.Checks.Any(c => c.Status == "failed")))
                throw new DomainException("The report does not match the test outcome.");
            var flowIds = FeaturePlanner.Plan(project.Value.Features).SelectMany(f => f.FlowIds).Distinct().ToArray();
            report = report with { FlowCoverage = flowIds.Select(id => new FlowCoverage(id, report.Checks
                .Where(c => c.Name.Contains("[flow:" + id + "]", StringComparison.OrdinalIgnoreCase) && c.Status != "skipped")
                .Select(c => c.Name).ToArray())).ToArray() };
        }
        else if (workerId is null && report is not null)
            throw new DomainException("Structured reports require a registered worker.");
        var successful = !infrastructureError && (job.Phase == "red" ? expectedFailure && !passed : passed);
        if (successful)
            await factory.Change(job.ProjectId, job.ProjectRevision,
                p => job.Phase == "red" ? p.RecordRed(true, summary) : p.RecordGreen(true, summary), ct);
        await store.Save("job", id.ToString(), job with
        {
            Status = infrastructureError ? "error" : successful ? "succeeded" : "failed",
            Summary = summary, Report = infrastructureError ? null : report, Lease = null, LeaseUntil = null
        }, item.Revision, ct);
    }
}
