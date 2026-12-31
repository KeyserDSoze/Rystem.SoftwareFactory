using Factory.Domains;

namespace Factory.Business;

public sealed class ArtifactAnnotations(IDocumentStore store, FactoryService factory)
{
    private static string Key(Guid id) => id.ToString();
    private static Artifact Find(SoftwareProject project, string path)
    {
        Artifact.ValidatePath(path);
        return project.Artifacts.FirstOrDefault(a => a.Path == path)
            ?? throw new DomainException("Artifact not found.");
    }
    private static AnnotationThread View(AnnotationThread thread, SoftwareProject project) => thread with
    {
        Outdated = project.Artifacts.FirstOrDefault(a => a.Path == thread.Anchor.Path) is not { } artifact ||
            AnnotationAnchor.Hash(artifact.Content) != thread.Anchor.ContentHash
    };

    public sealed record AnnotationPage(Stored<AnnotationThread>[] Items, int Total, int? NextOffset, Dictionary<string, int> StatusCounts);
    public sealed record ContextMessage(string Author, string Body);
    public sealed record ContextThread(Guid Id, string Path, string Quote, bool Outdated, string Status, string Tag, ContextMessage[] Messages);

    public async Task<Stored<AnnotationThread>[]> List(Guid projectId, string? path, CancellationToken ct)
    {
        var project = (await factory.Project(projectId, ct)).Value;
        if (path is not null) Artifact.ValidatePath(path);
        return (await store.List<AnnotationThread>("artifact-annotation", ct))
            .Where(s => s.Value.ProjectId == projectId && !s.Value.Withdrawn && (path is null || s.Value.Anchor.Path == path))
            .OrderByDescending(s => s.Value.Messages[0].At).ThenBy(s => s.Value.Id)
            .Select(s => s with { Value = View(s.Value, project) }).ToArray();
    }

    private static Stored<AnnotationThread>[] Match(Stored<AnnotationThread>[] threads, AnnotationFilter filter)
    {
        if (filter.Offset < 0) throw new DomainException("Invalid annotation page.");
        var status = string.IsNullOrEmpty(filter.Status) ? "any" : filter.Status;
        if (status is not ("any" or "pending")) AnnotationThread.ValidateStatus(status);
        var tag = string.IsNullOrWhiteSpace(filter.Tag) ? null : AnnotationThread.NormalizeTag(filter.Tag);
        if (!string.IsNullOrEmpty(filter.Path)) Artifact.ValidatePath(filter.Path);
        return threads.Where(t => (string.IsNullOrEmpty(filter.Path) || t.Value.Anchor.Path == filter.Path) &&
            (tag is null || string.Equals(t.Value.Tag, tag, StringComparison.OrdinalIgnoreCase)) &&
            (status == "any" || (status == "pending" ? t.Value.Status is "open" or "later" : t.Value.Status == status))).ToArray();
    }

    public async Task<AnnotationPage> Search(Guid projectId, AnnotationFilter filter, CancellationToken ct, int limit = 20)
    {
        if (limit is < 1 or > 100) throw new DomainException("Invalid annotation page.");
        var all = await List(projectId, null, ct);
        var counts = new[] { "open", "later", "handled", "dismissed" }
            .ToDictionary(s => s, s => Match(all, filter with { Status = s }).Length);
        var filtered = Match(all, filter);
        var items = filtered.Skip(filter.Offset).Take(limit).ToArray();
        return new(items, filtered.Length, (long)filter.Offset + items.Length < filtered.Length ? filter.Offset + items.Length : null, counts);
    }

    public sealed record StatusPlan(Guid ThreadId, AnnotationAnchor Anchor, string Tag, string Before, string After,
        long Revision, long? AppliedRevision = null);

    public async Task<StatusPlan[]> PlanStatuses(Guid projectId, AnnotationFilter filter, Guid[]? ids, string status, CancellationToken ct)
    {
        AnnotationThread.ValidateStatus(status);
        if (filter.Offset != 0 || (ids is { Length: > 100 }) || (ids is not null && ids.Distinct().Count() != ids.Length) ||
            ((ids?.Length ?? 0) == 0 && string.IsNullOrWhiteSpace(filter.Status) && string.IsNullOrWhiteSpace(filter.Tag) && string.IsNullOrWhiteSpace(filter.Path)))
            throw new DomainException("Choose explicit threads or a filter for the status proposal.");
        var matches = Match(await List(projectId, null, ct), filter);
        if (ids is { Length: > 0 })
        {
            var selected = ids.ToHashSet();
            matches = matches.Where(t => selected.Contains(t.Value.Id)).ToArray();
            if (matches.Length != ids.Length) throw new DomainException("Some selected threads do not match the project or filters.");
        }
        if (matches.Length > 100) throw new DomainException("Narrow the filter to at most 100 threads.");
        var plan = matches.Where(t => t.Value.Status != status)
            .Select(t => new StatusPlan(t.Value.Id, t.Value.Anchor, t.Value.Tag, t.Value.Status, status, t.Revision)).ToArray();
        if (plan.Length == 0) throw new DomainException("No matching threads need a status change.");
        return plan;
    }

    public async Task<AnnotationAnchor> Anchor(Guid projectId, long projectRevision, string path, int start, string quote, CancellationToken ct)
    {
        var project = await factory.Project(projectId, ct);
        if (project.Revision != projectRevision) throw new ConcurrencyException();
        return AnnotationAnchor.Create(Find(project.Value, path), start, quote);
    }

    public async Task<Stored<AnnotationThread>> Create(Guid projectId, long projectRevision, string path, int start,
        string quote, string body, CancellationToken ct, string author = "User", string? tag = null)
    {
        var anchor = await Anchor(projectId, projectRevision, path, start, quote, ct);
        var thread = new AnnotationThread(Guid.NewGuid(), projectId, anchor, [AnnotationMessage.Create(author, body)],
            Tag: AnnotationThread.NormalizeTag(tag));
        return new(thread, await store.Save("artifact-annotation", Key(thread.Id), thread, 0, ct));
    }

    private async Task<(Stored<AnnotationThread> Thread, SoftwareProject Project)> Get(Guid projectId, Guid id, CancellationToken ct)
    {
        var project = (await factory.Project(projectId, ct)).Value;
        var thread = await store.Get<AnnotationThread>("artifact-annotation", Key(id), ct);
        if (thread is null || thread.Value.ProjectId != projectId || thread.Value.Withdrawn) throw new KeyNotFoundException();
        return (thread, project);
    }

    public async Task<Stored<AnnotationThread>> Reply(Guid projectId, Guid id, long revision, string body, CancellationToken ct)
    {
        var (thread, project) = await Get(projectId, id, ct);
        if (thread.Revision != revision) throw new ConcurrencyException();
        if (thread.Value.Messages.Length >= 30) throw new DomainException("This thread has reached its message limit.");
        var updated = thread.Value with { Messages = [.. thread.Value.Messages, AnnotationMessage.Create("User", body)], Status = "open" };
        return new(View(updated, project), await store.Save("artifact-annotation", Key(id), updated, revision, ct));
    }

    public async Task<Stored<AnnotationThread>> Read(Guid projectId, Guid id, CancellationToken ct)
    {
        var (thread, project) = await Get(projectId, id, ct);
        return thread with { Value = View(thread.Value, project) };
    }

    public Task<Stored<AnnotationThread>> Resolve(Guid projectId, Guid id, long revision, bool resolved, CancellationToken ct) =>
        SetStatus(projectId, id, revision, resolved ? "handled" : "open", ct);

    public async Task<Stored<AnnotationThread>> SetStatus(Guid projectId, Guid id, long revision, string status, CancellationToken ct)
    {
        AnnotationThread.ValidateStatus(status);
        var (thread, project) = await Get(projectId, id, ct);
        if (thread.Revision != revision) throw new ConcurrencyException();
        var updated = thread.Value with { Status = status };
        return new(View(updated, project), await store.Save("artifact-annotation", Key(id), updated, revision, ct));
    }

    public async Task<(DocumentUpdate<AnnotationThread>[] Updates, Stored<AnnotationThread>[] Results)> PrepareStatuses(
        Guid projectId, AnnotationStatusChange[] changes, CancellationToken ct)
    {
        if (changes is null || changes.Length is < 1 or > 100 || changes.Any(c => c is null || c.Revision <= 0) ||
            changes.Select(c => c.Id).Distinct().Count() != changes.Length)
            throw new DomainException("Choose 1 to 100 distinct threads with revisions.");
        foreach (var change in changes) AnnotationThread.ValidateStatus(change.Status);
        var current = (await List(projectId, null, ct)).ToDictionary(t => t.Value.Id);
        var updates = new List<DocumentUpdate<AnnotationThread>>();
        foreach (var change in changes)
        {
            if (!current.TryGetValue(change.Id, out var thread)) throw new KeyNotFoundException();
            if (thread.Revision != change.Revision) throw new ConcurrencyException();
            // Outdated is a view property and is recalculated from the current artifact.
            updates.Add(new(Key(change.Id), thread.Value with { Status = change.Status, Outdated = false }, change.Revision));
        }
        var results = changes.Select(c => new Stored<AnnotationThread>(current[c.Id].Value with { Status = c.Status }, c.Revision + 1)).ToArray();
        return ([.. updates], results);
    }

    public async Task<Stored<AnnotationThread>[]> SetStatuses(Guid projectId, AnnotationStatusChange[] changes, CancellationToken ct)
    {
        var prepared = await PrepareStatuses(projectId, changes, ct);
        await store.SaveMany("artifact-annotation", prepared.Updates, ct);
        return prepared.Results;
    }

    public async Task<Stored<AnnotationThread>> SetTag(Guid projectId, Guid id, long revision, string tag, CancellationToken ct)
    {
        var normalized = AnnotationThread.NormalizeTag(tag);
        var (thread, project) = await Get(projectId, id, ct);
        if (thread.Revision != revision) throw new ConcurrencyException();
        var updated = thread.Value with { Tag = normalized };
        return new(View(updated, project), await store.Save("artifact-annotation", Key(id), updated, revision, ct));
    }

    public async Task Withdraw(Guid projectId, Guid id, long revision, CancellationToken ct)
    {
        var (thread, _) = await Get(projectId, id, ct);
        if (thread.Revision != revision) throw new ConcurrencyException();
        await store.Save("artifact-annotation", Key(id), thread.Value with { Withdrawn = true }, revision, ct);
    }

    public Task<ContextThread[]> Context(Guid projectId, CancellationToken ct) => Briefs(projectId, null, true, ct);

    public async Task<ContextThread[]> Briefs(Guid projectId, string? path, bool openOnly, CancellationToken ct)
    {
        static string Clip(string s, int max) => s.Length <= max ? s : s[..max];
        return (await List(projectId, path, ct)).Where(t => !openOnly || t.Value.Status == "open").Take(8)
            .Select(t => new ContextThread(t.Value.Id, t.Value.Anchor.Path, Clip(t.Value.Anchor.Quote, 500), t.Value.Outdated, t.Value.Status, t.Value.Tag,
                t.Value.Messages.TakeLast(3).Select(m => new ContextMessage(m.Author, Clip(m.Body, 500))).ToArray())).ToArray();
    }
}
