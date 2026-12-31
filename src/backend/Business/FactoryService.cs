using Factory.Domains;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace Factory.Business;

public sealed record ProjectVersion(Guid ProjectId, long Revision, ProjectStage Stage, DateTimeOffset SavedAt, SoftwareProject Project);
public sealed record ProjectVersionInfo(long Revision, ProjectStage Stage, DateTimeOffset SavedAt);

public sealed class FactoryService(IDocumentStore store, IAiRouter ai, ISettingsReplica replicas)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string SettingsId = "default";

    public async Task<Stored<FactorySettings>> Settings(CancellationToken ct) =>
        await store.Get<FactorySettings>("settings", SettingsId, ct) ?? new(FactorySettings.Default(), 0);

    public async Task<Stored<FactorySettings>> SaveSettings(FactorySettings settings, long revision, CancellationToken ct)
    {
        settings.Validate();
        var next = await store.Save("settings", SettingsId, settings, revision, ct);
        return new(settings, next);
    }

    public async Task ExportSettings(string provider, string target, CancellationToken ct) =>
        await replicas.Export(provider, target, (await Settings(ct)).Value, ct);

    public async Task<Stored<FactorySettings>> ImportSettings(string provider, string target, long revision, CancellationToken ct) =>
        await SaveSettings(await replicas.Import(provider, target, ct), revision, ct);

    public async Task<SoftwareSuite> CreateSuite(string name, CancellationToken ct)
    {
        var suite = SoftwareSuite.Create(name);
        await store.Save("suite", suite.Id.ToString(), suite, 0, ct);
        return suite;
    }

    public Task<Stored<SoftwareSuite>[]> Suites(CancellationToken ct) => store.List<SoftwareSuite>("suite", ct);
    public Task<Stored<SoftwareProject>[]> Projects(CancellationToken ct) => store.List<SoftwareProject>("project", ct);
    public async Task<Stored<SoftwareProject>> Project(Guid id, CancellationToken ct) =>
        await store.Get<SoftwareProject>("project", id.ToString(), ct) ?? throw new KeyNotFoundException("Project not found.");

    public async Task<Stored<SoftwareProject>> Create(string name, string brief, Guid? suiteId, string[]? platforms, CancellationToken ct)
    {
        if (suiteId is not null && await store.Get<SoftwareSuite>("suite", suiteId.ToString()!, ct) is null)
            throw new DomainException("Suite not found.");
        var project = SoftwareProject.Create(Guid.NewGuid(), name, brief, suiteId, platforms);
        return new(project, await store.Save("project", project.Id.ToString(), project, 0, ct));
    }

    public async Task<Stored<SoftwareProject>> Change(Guid id, long revision, Func<SoftwareProject, SoftwareProject> change, CancellationToken ct)
    {
        var current = await Project(id, ct);
        if (current.Revision != revision) throw new ConcurrencyException();
        var updated = change(current.Value);
        return await Persist(current, updated, ct);
    }

    private async Task<Stored<SoftwareProject>> Persist(Stored<SoftwareProject> current, SoftwareProject updated, CancellationToken ct)
    {
        var id = current.Value.Id;
        var key = id + ":" + current.Revision;
        var snapshot = new ProjectVersion(id, current.Revision, current.Value.Stage, DateTimeOffset.UtcNow, current.Value);
        try { await store.Save("project-version", key, snapshot, 0, ct); }
        catch (ConcurrencyException) { } // An immutable snapshot for this revision already exists.
        return new(updated, await store.Save("project", id.ToString(), updated, current.Revision, ct));
    }

    public async Task<ProjectVersionInfo[]> Versions(Guid id, CancellationToken ct)
    {
        await Project(id, ct);
        return (await store.List<ProjectVersion>("project-version", ct)).Select(x => x.Value)
            .Where(x => x.ProjectId == id).OrderByDescending(x => x.Revision)
            .Select(x => new ProjectVersionInfo(x.Revision, x.Stage, x.SavedAt)).ToArray();
    }
    public async Task<ProjectVersion> Version(Guid id, long revision, CancellationToken ct) =>
        (await store.Get<ProjectVersion>("project-version", id + ":" + revision, ct))?.Value ?? throw new KeyNotFoundException();
    public async Task<Stored<SoftwareProject>> Restore(Guid id, long target, long revision, CancellationToken ct)
    {
        var snapshot = await Version(id, target, ct);
        if (snapshot.ProjectId != id || snapshot.Revision >= revision) throw new DomainException("Select an earlier project revision.");
        return await Change(id, revision, _ => snapshot.Project, ct);
    }

    private sealed record FeatureResponse(Feature[] Features);
    private sealed record ArtifactResponse(Artifact[] Artifacts);

    private static string Context(SoftwareProject project, string? failure = null, string? guidance = null, ProjectStakeholders? stakeholders = null,
        ArtifactAnnotations.ContextThread[]? annotations = null)
    {
        var relevant = project.Artifacts.Where(a =>
            a.Path.StartsWith("src/", StringComparison.Ordinal) || a.Path.StartsWith("tests/", StringComparison.Ordinal) ||
            a.Path.StartsWith("specs/", StringComparison.Ordinal) || a.Path is "AGENTS.md" or "docs/test-flows.md" or "platforms.json")
            .Where(a => !a.Path.EndsWith("/README.md", StringComparison.Ordinal)).ToArray();
        return JsonSerializer.Serialize(new { project.Name, project.Brief, project.Platforms, project.Features,
            artifacts = relevant, project.Red, project.Green, failure, standingGuidance = guidance, stakeholders, annotations }, Json);
    }

    private Task<string> Ask(FactorySettings settings, string task, string instruction, string input,
        Guid projectId, long revision, CancellationToken ct) =>
        new SquadExecution(store, ai).Run(settings, task, instruction, input, projectId, revision, ct);

    public async Task<Stored<SoftwareProject>> Advance(Guid id, long revision, CancellationToken ct)
    {
        var current = await Project(id, ct);
        if (current.Revision != revision) throw new ConcurrencyException();
        var p = current.Value;
        var settings = (await Settings(ct)).Value;
        var guidance = await store.Get<ProjectGuidance>("project-guidance", id.ToString(), ct);
        var stakeholders = await store.Get<ProjectStakeholders>("project-stakeholders", id.ToString(), ct);
        var annotations = await new ArtifactAnnotations(store, this).Context(id, ct);
        string context = Context(p, guidance: guidance?.Value.Text, stakeholders: stakeholders?.Value, annotations: annotations);
        SoftwareProject next;
        switch (p.Stage)
        {
            case ProjectStage.Draft:
                var ideas = await Ask(settings, "brainstorm", "Propose a feature hierarchy for this software. Include assumptions and edge cases.", context, id, revision, ct);
                var design = await Ask(settings, "analysis", """
                    Return only JSON of the form
                    {"features":[{"id":"stock","name":"Stock","description":"Requirements","children":[],
                    "acceptanceCriteria":["Observable criterion"],"flows":[{"id":"stock-flow","description":"Scenario",
                    "featureIds":["stock"],"steps":["Step"],"expected":"Observable result"}]}]}.
                    Refine the ideas into functional requirements. Use unique lowercase slugs.
                    Each feature needs acceptance criteria and test flows. Add "dependsOn":["other-feature-id"] for explicit prerequisites.
                    Include cross-feature flows where appropriate. Dependencies must be acyclic.
                    """, context + "\nIdeas:\n" + ideas, id, revision, ct);
                next = p.SetDesign(Parse<FeatureResponse>(design).Features);
                break;
            case ProjectStage.DesignApproved:
                next = p.SetScript(Scaffold.Generate(p, settings.Language)
                    .Where(a => !p.Artifacts.Any(existing => string.Equals(existing.Path, a.Path, StringComparison.OrdinalIgnoreCase))).ToArray());
                break;
            case ProjectStage.ScriptApproved:
                var tests = await Ask(settings, "test-design", "Write failing tests first for the approved features. Tests must compile against the scaffold. For new .NET types use reflection to assert their existence before implementation. Use meaningful assertions and reference flow IDs. Return only JSON {\"artifacts\":[{\"path\":\"tests/...\",\"content\":\"...\"}]}. Use xUnit for .NET and Playwright for web. Cover cross-feature flows through the web and API where applicable. Include guide capture tests that save screenshots under guides/images when CAPTURE_GUIDES is set. You may replace starter files under tests/. For iOS use tests/ios/Unit and tests/ios/UI. For Android use tests/android/unit and tests/android/instrumented. For Unreal put all automation tests in tests/unreal/FactoryTests.cpp, included by the game module. For Blender use unittest files in tests/blender named test_*.py. Include test commands in a Markdown artifact under tests/.", context, id, revision, ct);
                next = p.SetTests(Parse<ArtifactResponse>(tests).Artifacts);
                break;
            case ProjectStage.RedVerified:
                var code = await Ask(settings, "implementation", "Implement the approved features to pass the recorded failing tests. Return only JSON {\"artifacts\":[{\"path\":\"src/...\",\"content\":\"...\"}]}. Preserve existing files and use the selected platforms and DDD layers.", context, id, revision, ct);
                next = p.SetCode(Parse<ArtifactResponse>(code).Artifacts);
                break;
            case ProjectStage.GreenVerified:
                var review = await Ask(settings, "review", "Review the implementation, tests and evidence. Return a concise Markdown review with risks and missing coverage. Do not claim unverified results.", context, id, revision, ct);
                next = p.SetReview(review);
                break;
            default:
                throw new DomainException("This stage requires approval or test evidence before continuing.");
        }
        return await Persist(current, next, ct);
    }

    public async Task<Stored<SoftwareProject>> Repair(Guid id, long revision, CancellationToken ct)
    {
        var current = await Project(id, ct);
        if (current.Revision != revision) throw new ConcurrencyException();
        var p = current.Value;
        if (p.Stage is not (ProjectStage.TestsReady or ProjectStage.CodeReady))
            throw new DomainException("Only a failed verification can be repaired.");
        var jobs = await store.List<VerificationJob>("job", ct);
        var failure = jobs.Select(j => j.Value).FirstOrDefault(j => j.ProjectId == id &&
            j.ProjectRevision == revision && j.Status == "failed");
        if (failure is null) throw new DomainException("No failed verification exists for this revision.");
        var settings = (await Settings(ct)).Value;
        var prefix = p.Stage == ProjectStage.TestsReady ? "tests/" : "src/";
        var task = p.Stage == ProjectStage.TestsReady ? "test-design" : "implementation";
        var guidance = await store.Get<ProjectGuidance>("project-guidance", id.ToString(), ct);
        var stakeholders = await store.Get<ProjectStakeholders>("project-stakeholders", id.ToString(), ct);
        var annotations = await new ArtifactAnnotations(store, this).Context(id, ct);
        var context = Context(p, failure.Summary, guidance?.Value.Text, stakeholders?.Value, annotations);
        var answer = await Ask(settings, task,
            "Correct the relevant files based on the verification report. Return only JSON " +
            "{\"artifacts\":[{\"path\":\"REPLACE_PATH\",\"content\":\"complete file content\"}]}. " +
            "All paths must start with " + prefix + ". Do not weaken tests to hide defects.", context, id, revision, ct);
        var files = Parse<ArtifactResponse>(answer).Artifacts;
        var next = p.Stage == ProjectStage.TestsReady ? p.RepairTests(files) : p.RepairCode(files);
        return await Persist(current, next, ct);
    }

    private static T Parse<T>(string text)
    {
        try
        {
            var clean = text.Trim();
            if (clean.StartsWith("```", StringComparison.Ordinal))
            {
                var first = clean.IndexOf('\n');
                var last = clean.LastIndexOf("```", StringComparison.Ordinal);
                if (first < 0 || last <= first) throw new JsonException();
                clean = clean[(first + 1)..last].Trim();
            }
            return JsonSerializer.Deserialize<T>(clean, Json) ?? throw new JsonException();
        }
        catch (JsonException) { throw new DomainException("The AI response did not match the required JSON format. Retry the step."); }
    }

    public static byte[] Archive(SoftwareProject project)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            ZipArchiveEntry Entry(string path)
            {
                var entry = zip.CreateEntry(path);
                entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
                return entry;
            }
            foreach (var artifact in project.Artifacts)
            {
                Artifact.ValidatePath(artifact.Path);
                var entry = Entry(artifact.Path);
                if (artifact.Path.EndsWith(".sh", StringComparison.Ordinal)) entry.ExternalAttributes = 0x81ED << 16;
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                writer.Write(artifact.Content);
            }
            if (project.Review is not null)
            {
                using var writer = new StreamWriter(Entry("reports/ai-review.md").Open());
                writer.Write(project.Review);
            }
            using var evidence = new StreamWriter(Entry("reports/test-evidence.json").Open());
            evidence.Write(JsonSerializer.Serialize(new { project.Red, project.Green }, Json));
        }
        return buffer.ToArray();
    }
}
