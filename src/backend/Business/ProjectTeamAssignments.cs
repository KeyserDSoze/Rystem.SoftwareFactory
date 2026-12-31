using Factory.Domains;

namespace Factory.Business;

public sealed record ProjectTeamSelection(Dictionary<string, string> PresetIds);

public sealed class ProjectTeamAssignments(IDocumentStore store, FactoryService factory)
{
    public async Task<Stored<ProjectTeamSelection>> Get(Guid projectId, CancellationToken ct)
    {
        await factory.Project(projectId, ct);
        return await store.Get<ProjectTeamSelection>("project-team-selection", projectId.ToString(), ct)
            ?? new(new(new()), 0);
    }

    public async Task<Stored<ProjectTeamSelection>> Save(Guid projectId, long revision, ProjectTeamSelection selection, CancellationToken ct)
    {
        await factory.Project(projectId, ct);
        await Validate(selection, ct);
        return new(selection, await store.Save("project-team-selection", projectId.ToString(), selection, revision, ct));
    }

    public async Task Validate(ProjectTeamSelection selection, CancellationToken ct)
    {
        if (selection?.PresetIds is null || selection.PresetIds.Count > ProjectTeamPresetRules.Kinds.Length ||
            selection.PresetIds.Any(kv => !ProjectTeamPresetRules.Kinds.Contains(kv.Key) || string.IsNullOrWhiteSpace(kv.Value)))
            throw new DomainException("Select valid project team presets.");
        var settings = (await factory.Settings(ct)).Value;
        foreach (var (kind, id) in selection.PresetIds) ProjectTeamPresetRules.Resolve(settings, kind, id);
    }
}
