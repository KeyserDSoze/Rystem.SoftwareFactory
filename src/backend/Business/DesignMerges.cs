using Factory.Domains;
using System.Text.Json;

namespace Factory.Business;

public sealed record DesignChange(string Id, Feature? Base, Feature? Ours, Feature? Theirs, Feature? Merged, bool Conflict);
public sealed record PlatformMerge(string[] Base, string[] Ours, string[] Theirs, string[] Merged, bool Conflict, bool Changed);
public sealed record DesignMergePreview(long TargetRevision, Guid SourceId, long SourceRevision, long BaseRevision,
    DesignChange[] Changes, string[] Order, string[] OursOrder, string[] TheirsOrder, bool OrderConflict, bool OrderChanged,
    PlatformMerge Platforms);
public sealed record DesignResolution(string Id, string Choice);

// Top-level features include their subtrees. Concurrent edits within a subtree
// require an explicit choice, keeping cross-feature validation in SetDesign.
public sealed class DesignMerges(IDocumentStore store, FactoryService factory)
{
    private static bool Equal<T>(T a, T b) => JsonSerializer.Serialize(a) == JsonSerializer.Serialize(b);
    private static void Editable(SoftwareProject p)
    {
        if (p.Stage is not (ProjectStage.DesignReady or ProjectStage.DesignApproved) || p.Artifacts.Length != 0)
            throw new DomainException("Design merges require a design-only project before scaffolding.");
    }
    public async Task<Stored<SoftwareProject>> Fork(Guid id, long revision, string name, CancellationToken ct)
    {
        var current = await factory.Project(id, ct);
        if (revision < 1 || revision > current.Revision) throw new DomainException("Choose an existing revision.");
        var basis = revision == current.Revision ? current.Value : (await factory.Version(id, revision, ct)).Project;
        Editable(basis);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120) throw new DomainException("A fork name is required.");
        var fork = basis with { Id = Guid.NewGuid(), Name = name.Trim(), Stage = ProjectStage.DesignReady,
            Repository = null, Red = null, Green = null, Review = null };
        await store.Save("project-fork", fork.Id.ToString(), new ProjectFork(fork.Id, id, revision, basis, "design"), 0, ct);
        return new(fork, await store.Save("project", fork.Id.ToString(), fork, 0, ct));
    }
    public async Task<ForkView[]> Forks(Guid id, CancellationToken ct)
    {
        await factory.Project(id, ct);
        var forks = (await store.List<ProjectFork>("project-fork", ct)).Select(x => x.Value)
            .Where(x => x.ParentId == id && x.Kind == "design");
        var projects = (await factory.Projects(ct)).ToDictionary(x => x.Value.Id);
        return forks.Where(f => projects.ContainsKey(f.ProjectId))
            .Select(f => new ForkView(f.ProjectId, projects[f.ProjectId].Value.Name, projects[f.ProjectId].Revision, f.BaseRevision)).ToArray();
    }
    private async Task<(Stored<SoftwareProject> Target, Stored<SoftwareProject> Source, ProjectFork Fork)> Inputs(
        Guid targetId, Guid sourceId, long sourceRevision, CancellationToken ct)
    {
        var fork = (await store.Get<ProjectFork>("project-fork", sourceId.ToString(), ct))?.Value
            ?? throw new DomainException("Design fork not found.");
        if (fork.ParentId != targetId || fork.Kind != "design") throw new DomainException("The design fork belongs to another project.");
        var target = await factory.Project(targetId, ct); var source = await factory.Project(sourceId, ct);
        if (source.Revision != sourceRevision) throw new ConcurrencyException();
        Editable(target.Value); Editable(source.Value);
        return (target, source, fork);
    }
    private static PlatformMerge MergePlatforms(string[] basis, string[] ours, string[] theirs)
    {
        // Each platform is a membership decision. Independent additions and removals commute.
        var b = basis.ToHashSet(); var o = ours.ToHashSet(); var t = theirs.ToHashSet();
        var merged = SoftwareProject.SupportedPlatforms.Where(p => o.Contains(p) == b.Contains(p) ? t.Contains(p) : o.Contains(p)).ToArray();
        bool conflict = merged.Length == 0;
        return new(basis, ours, theirs, merged, conflict, conflict || !o.SetEquals(merged));
    }
    private static DesignMergePreview PreviewFiles(Stored<SoftwareProject> target, Stored<SoftwareProject> source, ProjectFork fork)
    {
        var basis = fork.Base.Features.ToDictionary(f => f.Id);
        var ours = target.Value.Features.ToDictionary(f => f.Id);
        var theirs = source.Value.Features.ToDictionary(f => f.Id);
        var changes = new List<DesignChange>();
        foreach (var id in basis.Keys.Concat(ours.Keys).Concat(theirs.Keys).Distinct())
        {
            var b = basis.GetValueOrDefault(id); var o = ours.GetValueOrDefault(id); var t = theirs.GetValueOrDefault(id);
            if (Equal(t, b) || Equal(o, t)) continue;
            bool conflict = !Equal(o, b);
            changes.Add(new(id, b, o, t, conflict ? null : t, conflict));
        }
        var common = basis.Keys.Where(id => ours.ContainsKey(id) && theirs.ContainsKey(id)).ToHashSet();
        string[] Seq(IEnumerable<Feature> fs) => fs.Where(f => common.Contains(f.Id)).Select(f => f.Id).ToArray();
        var bo = Seq(fork.Base.Features); var oo = Seq(target.Value.Features); var to = Seq(source.Value.Features);
        bool oursMoved = !bo.SequenceEqual(oo), theirsMoved = !bo.SequenceEqual(to);
        bool orderConflict = oursMoved && theirsMoved && !oo.SequenceEqual(to);
        var oursOrder = target.Value.Features.Select(f => f.Id).ToArray();
        var theirsOrder = source.Value.Features.Select(f => f.Id).ToArray();
        var order = (theirsMoved && !oursMoved ? theirsOrder.Concat(oursOrder) : oursOrder.Concat(theirsOrder)).Distinct().ToArray();
        return new(target.Revision, source.Value.Id, source.Revision, fork.BaseRevision, [.. changes],
            order, oursOrder, theirsOrder, orderConflict, (theirsMoved && !oursMoved) || orderConflict,
            MergePlatforms(fork.Base.Platforms, target.Value.Platforms, source.Value.Platforms));
    }
    public async Task<DesignMergePreview> Preview(Guid targetId, Guid sourceId, long sourceRevision, CancellationToken ct)
    {
        var (target, source, fork) = await Inputs(targetId, sourceId, sourceRevision, ct);
        return PreviewFiles(target, source, fork);
    }
    public async Task<Stored<SoftwareProject>> Apply(Guid targetId, long revision, Guid sourceId, long sourceRevision,
        DesignResolution[] resolutions, string? orderChoice, CancellationToken ct, string? platformChoice = null)
    {
        var (target, source, fork) = await Inputs(targetId, sourceId, sourceRevision, ct);
        if (target.Revision != revision) throw new ConcurrencyException();
        foreach (var id in new[] { targetId, sourceId })
            if ((await store.Get<AutopilotSession>("autopilot", id.ToString(), ct))?.Value.Status is "running" or "waiting")
                throw new DomainException("Stop autopilot before merging the design.");
        var preview = PreviewFiles(target, source, fork);
        if (resolutions is null || resolutions.Any(r => r is null || r.Choice is not ("ours" or "theirs" or "base") ||
            !preview.Changes.Any(c => c.Id == r.Id && c.Conflict)) ||
            resolutions.Select(r => r.Id).Distinct().Count() != resolutions.Length ||
            preview.Changes.Any(c => c.Conflict && !resolutions.Any(r => r.Id == c.Id)) ||
            (preview.OrderConflict && orderChoice is not ("ours" or "theirs")) ||
            (preview.Platforms.Conflict && platformChoice is not ("ours" or "theirs" or "base")))
            throw new DomainException("Resolve each conflicting feature and order explicitly.");
        var features = target.Value.Features.ToDictionary(f => f.Id);
        foreach (var change in preview.Changes)
        {
            var value = !change.Conflict ? change.Merged : resolutions.Single(r => r.Id == change.Id).Choice switch
            {
                "ours" => change.Ours, "theirs" => change.Theirs, _ => change.Base
            };
            if (value is null) features.Remove(change.Id); else features[change.Id] = value;
        }
        var order = preview.OrderConflict && orderChoice == "theirs"
            ? preview.TheirsOrder.Concat(preview.OursOrder).Distinct().ToArray() : preview.Order;
        var merged = order.Where(features.ContainsKey).Select(id => features[id]).ToArray();
        var platforms = preview.Platforms.Conflict ? platformChoice switch
        {
            "ours" => preview.Platforms.Ours, "theirs" => preview.Platforms.Theirs, _ => preview.Platforms.Base
        } : preview.Platforms.Merged;
        if (Equal(merged, target.Value.Features) && target.Value.Platforms.ToHashSet().SetEquals(platforms))
            throw new DomainException("There are no design changes to apply.");
        var updated = await factory.Change(targetId, revision,
            p => p.SetPlatforms(platforms).SetDesign(merged) with { Red = null, Green = null, Review = null }, ct);
        await store.Save("design-merge", Guid.NewGuid().ToString(),
            new { TargetId = targetId, TargetRevision = revision, SourceId = sourceId, SourceRevision = sourceRevision,
                fork.BaseRevision, Resolutions = resolutions, OrderChoice = orderChoice, PlatformChoice = platformChoice, At = DateTimeOffset.UtcNow }, 0, ct);
        return updated;
    }
}
