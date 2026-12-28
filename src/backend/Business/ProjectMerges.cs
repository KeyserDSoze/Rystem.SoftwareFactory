using Factory.Domains;
using System.Text.Json;

namespace Factory.Business;

public sealed record ProjectFork(Guid ProjectId, Guid ParentId, long BaseRevision, SoftwareProject Base, string Kind = "files");
public sealed record MergeFile(string Path, string? Base, string? Ours, string? Theirs, string? Merged, bool Conflict);
public sealed record ForkView(Guid Id, string Name, long Revision, long BaseRevision);
public sealed record MergeResolution(string Path, string? Content);
public sealed record MergePreview(Guid TargetId, long TargetRevision, Guid SourceId, long SourceRevision,
    long BaseRevision, MergeFile[] Files);
public sealed record MergeAudit(Guid Id, Guid TargetId, long TargetRevision, Guid SourceId, long SourceRevision,
    long BaseRevision, string[] ResolvedPaths, DateTimeOffset At);

public sealed class ProjectMerges(IDocumentStore store, FactoryService factory)
{
    private static bool Equal<T>(T a, T b) => JsonSerializer.Serialize(a) == JsonSerializer.Serialize(b);

    public async Task<Stored<SoftwareProject>> Fork(Guid id, long revision, string name, CancellationToken ct)
    {
        var current = await factory.Project(id, ct);
        if (revision < 1 || revision > current.Revision) throw new DomainException("Choose an existing revision.");
        var basis = revision == current.Revision ? current.Value : (await factory.Version(id, revision, ct)).Project;
        if ((int)basis.Stage < (int)ProjectStage.ScriptReady) throw new DomainException("Fork after the scaffold is ready.");
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120) throw new DomainException("A fork name is required.");
        var fork = basis with { Id = Guid.NewGuid(), Name = name.Trim(), Repository = null };
        if (fork.Stage is ProjectStage.GreenVerified or ProjectStage.Reviewed)
            fork = fork with { Stage = ProjectStage.CodeReady, Green = null, Review = null };
        await store.Save("project-fork", fork.Id.ToString(), new ProjectFork(fork.Id, id, revision, basis), 0, ct);
        return new(fork, await store.Save("project", fork.Id.ToString(), fork, 0, ct));
    }

    public async Task<ForkView[]> Forks(Guid id, CancellationToken ct)
    {
        await factory.Project(id, ct);
        var forks = (await store.List<ProjectFork>("project-fork", ct)).Select(x => x.Value).Where(x => x.ParentId == id && x.Kind == "files");
        var projects = (await factory.Projects(ct)).ToDictionary(p => p.Value.Id);
        return forks.Where(f => projects.ContainsKey(f.ProjectId))
            .Select(f => new ForkView(f.ProjectId, projects[f.ProjectId].Value.Name, projects[f.ProjectId].Revision, f.BaseRevision)).ToArray();
    }

    private async Task<(Stored<SoftwareProject> Target, Stored<SoftwareProject> Source, ProjectFork Fork)> Inputs(
        Guid targetId, Guid sourceId, long sourceRevision, CancellationToken ct)
    {
        var fork = (await store.Get<ProjectFork>("project-fork", sourceId.ToString(), ct))?.Value
            ?? throw new DomainException("The source is not a project fork.");
        if (fork.ParentId != targetId || fork.Kind != "files") throw new DomainException("The file fork belongs to a different project.");
        var target = await factory.Project(targetId, ct);
        var source = await factory.Project(sourceId, ct);
        if (source.Revision != sourceRevision) throw new ConcurrencyException();
        if ((int)target.Value.Stage < (int)ProjectStage.ScriptReady || (int)source.Value.Stage < (int)ProjectStage.ScriptReady)
            throw new DomainException("Both projects must retain an approved scaffold.");
        if (!Equal(target.Value.Features, fork.Base.Features) || !Equal(source.Value.Features, fork.Base.Features) ||
            !Equal(target.Value.Platforms, fork.Base.Platforms) || !Equal(source.Value.Platforms, fork.Base.Platforms))
            throw new DomainException("This merge supports files only. Reconcile design and platform changes first.");
        return (target, source, fork);
    }

    private static Dictionary<string, string> Files(SoftwareProject project)
    {
        if (project.Artifacts.Length > 1000 || project.Artifacts.Sum(a => (long)a.Content.Length) > 10_000_000)
            throw new DomainException("Project exceeds the merge size limit.");
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in project.Artifacts)
        {
            Artifact.ValidatePath(a.Path);
            if (a.Content.Length > 1_000_000 || !map.TryAdd(a.Path, a.Content))
                throw new DomainException("Invalid or duplicate file path.");
        }
        return map;
    }

    private static MergePreview PreviewFiles(Stored<SoftwareProject> target, Stored<SoftwareProject> source, ProjectFork fork)
    {
        var basis = Files(fork.Base); var ours = Files(target.Value); var theirs = Files(source.Value);
        var paths = basis.Keys.Concat(ours.Keys).Concat(theirs.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.Ordinal).ToArray();
        var result = new List<MergeFile>();
        int divergent = 0;
        foreach (var path in paths)
        {
            var b = basis.GetValueOrDefault(path); var o = ours.GetValueOrDefault(path); var t = theirs.GetValueOrDefault(path);
            if (t == b || o == t) continue;
            bool costly = b != o && b != t && o is not null && t is not null && b is not null;
            var merge = costly && ++divergent > 64 ? new TextMerge(null, true) : ThreeWayText.Merge(b, o, t);
            if (merge.Conflict || merge.Content != o) result.Add(new(path, b, o, t, merge.Content, merge.Conflict));
        }
        return new(target.Value.Id, target.Revision, source.Value.Id, source.Revision, fork.BaseRevision, [.. result]);
    }

    public async Task<MergePreview> Preview(Guid targetId, Guid sourceId, long sourceRevision, CancellationToken ct)
    {
        var (target, source, fork) = await Inputs(targetId, sourceId, sourceRevision, ct);
        return PreviewFiles(target, source, fork);
    }

    public async Task<Stored<SoftwareProject>> Apply(Guid targetId, long revision, Guid sourceId, long sourceRevision,
        MergeResolution[] resolutions, CancellationToken ct)
    {
        var (target, source, fork) = await Inputs(targetId, sourceId, sourceRevision, ct);
        if (target.Revision != revision) throw new ConcurrencyException();
        foreach (var id in new[] { targetId, sourceId })
        {
            var pilot = await store.Get<AutopilotSession>("autopilot", id.ToString(), ct);
            if (pilot?.Value.Status is "running" or "waiting") throw new DomainException("Stop autopilot before merging.");
        }
        var preview = PreviewFiles(target, source, fork);
        if (preview.Files.Length == 0) throw new DomainException("There are no incoming changes.");
        if (resolutions is null || resolutions.Any(r => r is null || r.Content?.Length > 1_000_000) ||
            resolutions.Select(r => r.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count() != resolutions.Length ||
            resolutions.Any(r => !preview.Files.Any(f => f.Conflict && f.Path == r.Path)) ||
            preview.Files.Any(f => f.Conflict && !resolutions.Any(r => r.Path == f.Path)))
            throw new DomainException("Resolve each conflicting file exactly once.");
        var files = Files(target.Value);
        foreach (var change in preview.Files)
        {
            var content = change.Conflict ? resolutions.Single(r => r.Path == change.Path).Content : change.Merged;
            if (content is null) files.Remove(change.Path); else files[change.Path] = content;
        }
        if (files.Count > 1000 || files.Values.Sum(x => (long)x.Length) > 10_000_000)
            throw new DomainException("Merged project exceeds the size limit.");
        bool tests = preview.Files.Any(f => f.Path.StartsWith("tests/", StringComparison.Ordinal));
        bool code = preview.Files.Any(f => f.Path.StartsWith("src/", StringComparison.Ordinal));
        bool scaffold = preview.Files.Any(f => !f.Path.StartsWith("tests/", StringComparison.Ordinal) &&
            !f.Path.StartsWith("src/", StringComparison.Ordinal));
        if (code && (tests || scaffold))
            throw new DomainException("Merge scaffold or tests first, then verify failing tests before merging implementation files.");
        if (code && (target.Value.Red is null || target.Value.Red.Passed))
            throw new DomainException("Verify failing tests before merging implementation files.");
        if (tests && !files.Keys.Any(p => p.StartsWith("tests/", StringComparison.Ordinal)))
            throw new DomainException("A merge must retain test files.");
        var updated = await factory.Change(targetId, revision, p => p with {
            Artifacts = files.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => new Artifact(f.Key, f.Value)).ToArray(),
            Stage = scaffold ? ProjectStage.ScriptReady : tests ? ProjectStage.TestsReady : ProjectStage.CodeReady,
            Red = scaffold || tests ? null : p.Red, Green = null, Review = null
        }, ct);
        var audit = new MergeAudit(Guid.NewGuid(), targetId, revision, sourceId, sourceRevision, fork.BaseRevision,
            resolutions.Select(r => r.Path).ToArray(), DateTimeOffset.UtcNow);
        await store.Save("project-merge", audit.Id.ToString(), audit, 0, ct);
        return updated;
    }
}
