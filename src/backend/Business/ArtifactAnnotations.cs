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

    public sealed record ContextMessage(string Author, string Body);
    public sealed record ContextThread(Guid Id, string Path, string Quote, bool Outdated, string Status, ContextMessage[] Messages);

    public async Task<Stored<AnnotationThread>[]> List(Guid projectId, string? path, CancellationToken ct)
    {
        var project = (await factory.Project(projectId, ct)).Value;
        if (path is not null) Artifact.ValidatePath(path);
        return (await store.List<AnnotationThread>("artifact-annotation", ct))
            .Where(s => s.Value.ProjectId == projectId && !s.Value.Withdrawn && (path is null || s.Value.Anchor.Path == path))
            .OrderByDescending(s => s.Value.Messages[0].At).ThenBy(s => s.Value.Id)
            .Select(s => s with { Value = View(s.Value, project) }).ToArray();
    }

    public async Task<AnnotationAnchor> Anchor(Guid projectId, long projectRevision, string path, int start, string quote, CancellationToken ct)
    {
        var project = await factory.Project(projectId, ct);
        if (project.Revision != projectRevision) throw new ConcurrencyException();
        return AnnotationAnchor.Create(Find(project.Value, path), start, quote);
    }

    public async Task<Stored<AnnotationThread>> Create(Guid projectId, long projectRevision, string path, int start,
        string quote, string body, CancellationToken ct, string author = "User")
    {
        var anchor = await Anchor(projectId, projectRevision, path, start, quote, ct);
        var thread = new AnnotationThread(Guid.NewGuid(), projectId, anchor, [AnnotationMessage.Create(author, body)]);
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
            .Select(t => new ContextThread(t.Value.Id, t.Value.Anchor.Path, Clip(t.Value.Anchor.Quote, 500), t.Value.Outdated, t.Value.Status,
                t.Value.Messages.TakeLast(3).Select(m => new ContextMessage(m.Author, Clip(m.Body, 500))).ToArray())).ToArray();
    }
}
