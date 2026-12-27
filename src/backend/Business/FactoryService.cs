using Factory.Domains;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace Factory.Business;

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
        return new(updated, await store.Save("project", id.ToString(), updated, revision, ct));
    }

    private sealed record FeatureResponse(Feature[] Features);
    private sealed record ArtifactResponse(Artifact[] Artifacts);

    private static string Context(SoftwareProject project, string? failure = null)
    {
        var relevant = project.Artifacts.Where(a =>
            a.Path.StartsWith("src/", StringComparison.Ordinal) || a.Path.StartsWith("tests/", StringComparison.Ordinal) ||
            a.Path.StartsWith("specs/", StringComparison.Ordinal) || a.Path is "AGENTS.md" or "docs/test-flows.md" or "platforms.json")
            .Where(a => !a.Path.EndsWith("/README.md", StringComparison.Ordinal)).ToArray();
        return JsonSerializer.Serialize(new { project.Name, project.Brief, project.Platforms, project.Features,
            artifacts = relevant, project.Red, project.Green, failure }, Json);
    }

    private async Task<string> Ask(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
    {
        var roles = settings.Roles.Where(r => r.Task == task).ToArray();
        if (roles.Length == 0) return await ai.Complete(settings, task, instruction, input, ct);
        string response = "";
        foreach (var role in roles)
        {
            var routed = role.Targets is { Length: > 0 }
                ? settings with { Routes = new(settings.Routes) { [task] = role.Targets } } : settings;
            response = await ai.Complete(routed, task, instruction + "\nRole: " + role.Instructions +
                "\nUse the requested output language: " + settings.Language + ". Keep JSON keys unchanged.",
                input, ct);
            input += "\nPrevious role " + role.Id + ":\n" + response;
        }
        return response;
    }

    public async Task<Stored<SoftwareProject>> Advance(Guid id, long revision, CancellationToken ct)
    {
        var current = await Project(id, ct);
        if (current.Revision != revision) throw new ConcurrencyException();
        var p = current.Value;
        var settings = (await Settings(ct)).Value;
        string context = Context(p);
        SoftwareProject next;
        switch (p.Stage)
        {
            case ProjectStage.Draft:
                var ideas = await Ask(settings, "brainstorm", "Propose a feature hierarchy for this software. Include assumptions and edge cases.", context, ct);
                var design = await Ask(settings, "analysis", """
                    Return only JSON of the form
                    {"features":[{"id":"stock","name":"Stock","description":"Requirements","children":[],
                    "acceptanceCriteria":["Observable criterion"],"flows":[{"id":"stock-flow","description":"Scenario",
                    "featureIds":["stock"],"steps":["Step"],"expected":"Observable result"}]}]}.
                    Refine the ideas into functional requirements. Use unique lowercase slugs.
                    Each feature needs acceptance criteria and test flows. Include cross-feature flows where appropriate.
                    """, context + "\nIdeas:\n" + ideas, ct);
                next = p.SetDesign(Parse<FeatureResponse>(design).Features);
                break;
            case ProjectStage.DesignApproved:
                next = p.SetScript(Scaffold.Generate(p, settings.Language));
                break;
            case ProjectStage.ScriptApproved:
                var tests = await Ask(settings, "test-design", "Write failing tests first for the approved features. Tests must compile against the scaffold. For new .NET types use reflection to assert their existence before implementation. Use meaningful assertions and reference flow IDs. Return only JSON {\"artifacts\":[{\"path\":\"tests/...\",\"content\":\"...\"}]}. Use xUnit for .NET and Playwright for web. Cover cross-feature flows through the web and API where applicable. Include guide capture tests that save screenshots under guides/images when CAPTURE_GUIDES is set. You may replace starter files under tests/. For iOS use tests/ios/Unit and tests/ios/UI. For Android use tests/android/unit and tests/android/instrumented. For Unreal put all automation tests in tests/unreal/FactoryTests.cpp, included by the game module. For Blender use unittest files in tests/blender named test_*.py. Include test commands in a Markdown artifact under tests/.", context, ct);
                next = p.SetTests(Parse<ArtifactResponse>(tests).Artifacts);
                break;
            case ProjectStage.RedVerified:
                var code = await Ask(settings, "implementation", "Implement the approved features to pass the recorded failing tests. Return only JSON {\"artifacts\":[{\"path\":\"src/...\",\"content\":\"...\"}]}. Preserve existing files and use the selected platforms and DDD layers.", context, ct);
                next = p.SetCode(Parse<ArtifactResponse>(code).Artifacts);
                break;
            case ProjectStage.GreenVerified:
                var review = await Ask(settings, "review", "Review the implementation, tests and evidence. Return a concise Markdown review with risks and missing coverage. Do not claim unverified results.", context, ct);
                next = p.SetReview(review);
                break;
            default:
                throw new DomainException("This stage requires approval or test evidence before continuing.");
        }
        return new(next, await store.Save("project", id.ToString(), next, revision, ct));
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
        var context = Context(p, failure.Summary);
        var answer = await Ask(settings, task,
            "Correct the relevant files based on the verification report. Return only JSON " +
            "{\"artifacts\":[{\"path\":\"REPLACE_PATH\",\"content\":\"complete file content\"}]}. " +
            "All paths must start with " + prefix + ". Do not weaken tests to hide defects.", context, ct);
        var files = Parse<ArtifactResponse>(answer).Artifacts;
        var next = p.Stage == ProjectStage.TestsReady ? p.RepairTests(files) : p.RepairCode(files);
        return new(next, await store.Save("project", id.ToString(), next, revision, ct));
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
            foreach (var artifact in project.Artifacts)
            {
                Artifact.ValidatePath(artifact.Path);
                var entry = zip.CreateEntry(artifact.Path);
                if (artifact.Path.EndsWith(".sh", StringComparison.Ordinal)) entry.ExternalAttributes = 0x81ED << 16;
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                writer.Write(artifact.Content);
            }
            if (project.Review is not null)
            {
                using var writer = new StreamWriter(zip.CreateEntry("reports/ai-review.md").Open());
                writer.Write(project.Review);
            }
            using var evidence = new StreamWriter(zip.CreateEntry("reports/test-evidence.json").Open());
            evidence.Write(JsonSerializer.Serialize(new { project.Red, project.Green }, Json));
        }
        return buffer.ToArray();
    }
}
