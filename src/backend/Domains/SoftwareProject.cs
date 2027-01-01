using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Factory.Domains;

public sealed class DomainException(string message) : Exception(message) { }

public enum ProjectStage
{
    Draft, DesignReady, DesignApproved, ScriptReady, ScriptApproved,
    TestsReady, RedVerified, CodeReady, GreenVerified, Reviewed
}

public sealed record TestFlow(string Id, string Description, string[] FeatureIds, string[] Steps, string Expected);
public sealed record Feature(string Id, string Name, string Description, Feature[] Children,
    string[]? AcceptanceCriteria = null, TestFlow[]? Flows = null, string[]? DependsOn = null);

public sealed record Artifact(string Path, string Content)
{
    public static void ValidatePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 240 ||
            path.Contains('\\') || path.Contains(':') || path.Any(char.IsControl) ||
            path.Split('/').Any(s => string.IsNullOrWhiteSpace(s) || s is "." or ".."))
            throw new DomainException("Invalid relative artifact path.");
    }
}

public sealed record RepositorySource(string Repository, string Branch, string Commit,
    Dictionary<string, string> Baseline, string[] Skipped, Dictionary<string, string>? Modes = null);

public sealed record Evidence(bool Passed, string Summary, DateTimeOffset RecordedAt);

public sealed record SoftwareProject(
    Guid Id, string Name, string Brief, Guid? SuiteId, ProjectStage Stage,
    string[] Platforms, Feature[] Features, Artifact[] Artifacts, Evidence? Red, Evidence? Green, string? Review = null, RepositorySource? Repository = null)
{
    public static SoftwareProject Create(Guid id, string name, string brief, Guid? suiteId = null, string[]? platforms = null)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 ||
            string.IsNullOrWhiteSpace(brief) || brief.Length > 12000)
            throw new DomainException("A name and brief are required within the allowed length.");
        var selected = platforms ?? ["dotnet", "react"];
        ValidatePlatforms(selected);
        return new(id, name.Trim(), brief.Trim(), suiteId, ProjectStage.Draft, selected, [], [], null, null);
    }

    public static readonly string[] SupportedPlatforms = ["dotnet", "react", "ios", "android", "unreal", "blender"];

    private static void ValidatePlatforms(string[] selected)
    {
        if (selected is null || selected.Length == 0 || selected.Distinct().Count() != selected.Length ||
            selected.Any(p => !SupportedPlatforms.Contains(p)))
            throw new DomainException("Select at least one supported platform.");
    }

    public SoftwareProject SetPlatforms(string[] platforms)
    {
        if (Stage is not (ProjectStage.Draft or ProjectStage.DesignReady or ProjectStage.DesignApproved) || Artifacts.Length != 0)
            throw new DomainException("Change platforms before scaffolding.");
        ValidatePlatforms(platforms);
        return this with { Platforms = platforms, Stage = Features.Length == 0 ? ProjectStage.Draft : ProjectStage.DesignReady,
            Red = null, Green = null, Review = null };
    }

    private void Require(ProjectStage stage)
    {
        if (Stage != stage) throw new DomainException($"Expected {stage}, found {Stage}.");
    }

    public SoftwareProject SetDesign(Feature[] features)
    {
        if (Stage is not (ProjectStage.Draft or ProjectStage.DesignReady)) throw new DomainException("Design cannot be changed in this stage.");
        if (features is null || features.Length == 0) throw new DomainException("At least one feature is required.");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var flows = new List<TestFlow>();
        void Validate(Feature feature, int depth)
        {
            if (feature is null || depth > 8 || string.IsNullOrWhiteSpace(feature.Id) ||
                !Regex.IsMatch(feature.Id, "^[a-z0-9]+(?:-[a-z0-9]+)*$") || feature.Id.Length > 80 ||
                !ids.Add(feature.Id) || ids.Count > 500 || string.IsNullOrWhiteSpace(feature.Name) ||
                string.IsNullOrWhiteSpace(feature.Description) || feature.Children is null)
                throw new DomainException("Features need unique slugs, names and descriptions.");
            if (feature.AcceptanceCriteria is null || feature.AcceptanceCriteria.Length == 0 ||
                feature.AcceptanceCriteria.Any(string.IsNullOrWhiteSpace) || feature.Flows is null || feature.Flows.Length == 0)
                throw new DomainException("Each feature needs acceptance criteria and test flows.");
            flows.AddRange(feature.Flows);
            foreach (var child in feature.Children) Validate(child, depth + 1);
        }
        foreach (var feature in features) Validate(feature, 0);
        var flowIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var flow in flows)
            if (flow is null || string.IsNullOrWhiteSpace(flow.Id) || !flowIds.Add(flow.Id) ||
                string.IsNullOrWhiteSpace(flow.Description) || string.IsNullOrWhiteSpace(flow.Expected) ||
                flow.FeatureIds is null || flow.FeatureIds.Length == 0 || flow.FeatureIds.Any(id => !ids.Contains(id)) ||
                flow.Steps is null || flow.Steps.Length == 0 || flow.Steps.Any(string.IsNullOrWhiteSpace))
                throw new DomainException("Test flows need unique IDs, steps, expected results and valid feature references.");
        _ = FeaturePlanner.Plan(features);
        return this with { Features = features, Stage = ProjectStage.DesignReady };
    }

    public SoftwareProject ApproveDesign()
    {
        Require(ProjectStage.DesignReady);
        return this with { Stage = ProjectStage.DesignApproved };
    }

    private SoftwareProject AddArtifacts(Artifact[] artifacts, string? prefix, ProjectStage stage)
    {
        if (artifacts is null || artifacts.Length == 0) throw new DomainException("Artifacts are required.");
        var paths = Artifacts.Select(a => a.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var artifact in artifacts)
        {
            if (artifact is null) throw new DomainException("Invalid artifact.");
            Artifact.ValidatePath(artifact.Path);
            if ((prefix is not null && !artifact.Path.StartsWith(prefix, StringComparison.Ordinal)) ||
                artifact.Content is null || artifact.Content.Length > 1_000_000 || !paths.Add(artifact.Path))
                throw new DomainException($"Artifact path, size or uniqueness is invalid: {artifact.Path}.");
        }
        return this with { Artifacts = [.. Artifacts, .. artifacts], Stage = stage };
    }

    public SoftwareProject SetScript(Artifact[] artifacts)
    {
        Require(ProjectStage.DesignApproved);
        return artifacts.Length == 0 ? this with { Stage = ProjectStage.ScriptReady } :
            Replace(artifacts, "", ProjectStage.ScriptReady);
    }

    public SoftwareProject RepairScript(Artifact[] artifacts)
    {
        Require(ProjectStage.ScriptReady);
        return Replace(artifacts, "", ProjectStage.ScriptReady);
    }

    public SoftwareProject ApproveScript()
    {
        Require(ProjectStage.ScriptReady);
        return this with { Stage = ProjectStage.ScriptApproved };
    }

    public SoftwareProject SetTests(Artifact[] artifacts)
    {
        Require(ProjectStage.ScriptApproved);
        return Replace(artifacts, "tests/", ProjectStage.TestsReady);
    }

    public SoftwareProject RecordRed(bool failedAsExpected, string summary)
    {
        Require(ProjectStage.TestsReady);
        if (!failedAsExpected || string.IsNullOrWhiteSpace(summary)) throw new DomainException("A failing test with evidence is required.");
        return this with { Red = new(false, summary, DateTimeOffset.UtcNow), Stage = ProjectStage.RedVerified };
    }

    public SoftwareProject SetCode(Artifact[] artifacts)
    {
        Require(ProjectStage.RedVerified);
        if (artifacts is null || artifacts.Length == 0) throw new DomainException("Code artifacts are required.");
        var replacementPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var artifact in artifacts)
        {
            if (artifact is null) throw new DomainException("Invalid artifact.");
            Artifact.ValidatePath(artifact.Path);
            if (!artifact.Path.StartsWith("src/", StringComparison.Ordinal) || !replacementPaths.Add(artifact.Path))
                throw new DomainException("Code must use unique src/ paths.");
        }
        var retained = Artifacts.Where(a => !replacementPaths.Contains(a.Path)).ToArray();
        return (this with { Artifacts = retained }).AddArtifacts(artifacts, "src/", ProjectStage.CodeReady);
    }

    public SoftwareProject RecordGreen(bool passed, string summary)
    {
        Require(ProjectStage.CodeReady);
        if (!passed || string.IsNullOrWhiteSpace(summary)) throw new DomainException("Passing test evidence is required.");
        return this with { Green = new(true, summary, DateTimeOffset.UtcNow), Stage = ProjectStage.GreenVerified };
    }
    public SoftwareProject RepairTests(Artifact[] artifacts)
    {
        Require(ProjectStage.TestsReady);
        return Replace(artifacts, "tests/", ProjectStage.TestsReady);
    }

    public SoftwareProject RepairCode(Artifact[] artifacts)
    {
        Require(ProjectStage.CodeReady);
        return Replace(artifacts, "src/", ProjectStage.CodeReady);
    }

    public SoftwareProject ProposeArtifacts(Artifact[] artifacts)
    {
        if (artifacts is null || artifacts.Length is < 1 or > 12 ||
            artifacts.Any(a => a is null || a.Content is null) || artifacts.Sum(a => (long)a.Content.Length) > 150_000)
            throw new DomainException("Provide at most 12 bounded artifact changes.");
        var stage = Stage switch
        {
            ProjectStage.ScriptReady => ProjectStage.ScriptReady,
            ProjectStage.ScriptApproved or ProjectStage.TestsReady => ProjectStage.TestsReady,
            ProjectStage.RedVerified or ProjectStage.CodeReady => ProjectStage.CodeReady,
            _ => throw new DomainException("Artifact changes are unavailable at this stage.")
        };
        foreach (var artifact in artifacts)
        {
            Artifact.ValidatePath(artifact.Path);
            bool allowed = Stage switch
            {
                ProjectStage.ScriptReady => new[] { "docker/", "infra/", "scripts/", "docs/", "quality/", "vapt/" }
                    .Any(p => artifact.Path.StartsWith(p, StringComparison.Ordinal)),
                ProjectStage.ScriptApproved or ProjectStage.TestsReady => artifact.Path.StartsWith("tests/", StringComparison.Ordinal),
                _ => artifact.Path.StartsWith("src/", StringComparison.Ordinal)
            };
            if (!allowed) throw new DomainException("Artifact path does not match the current stage.");
        }
        var updated = Replace(artifacts, "", stage);
        return stage == ProjectStage.TestsReady ? updated with { Red = null, Green = null } :
            stage == ProjectStage.CodeReady ? updated with { Green = null } : updated;
    }

    // A reviewed file can be reopened explicitly. Test changes invalidate red and green
    // evidence; implementation changes retain red evidence and invalidate green.
    public SoftwareProject RegenerateArtifact(Artifact artifact)
    {
        if (artifact is null || artifact.Content is null || artifact.Content.Length is < 1 or > 150_000)
            throw new DomainException("Provide a bounded artifact.");
        Artifact.ValidatePath(artifact.Path);
        if (!Artifacts.Any(a => a.Path == artifact.Path)) throw new DomainException("Select an existing artifact.");
        if (artifact.Path.StartsWith("tests/", StringComparison.Ordinal) && (int)Stage >= (int)ProjectStage.ScriptApproved)
            return Replace([artifact], "tests/", ProjectStage.TestsReady) with { Red = null, Green = null, Review = null };
        if (artifact.Path.StartsWith("src/", StringComparison.Ordinal) && (int)Stage >= (int)ProjectStage.RedVerified && Red is { Passed: false })
            return Replace([artifact], "src/", ProjectStage.CodeReady) with { Green = null, Review = null };
        throw new DomainException("Regeneration requires a test or implementation file at a compatible stage.");
    }

    private SoftwareProject Replace(Artifact[] artifacts, string prefix, ProjectStage stage)
    {
        if (artifacts is null || artifacts.Length == 0) throw new DomainException("Artifacts are required.");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var artifact in artifacts)
        {
            if (artifact is null) throw new DomainException("Invalid artifact.");
            Artifact.ValidatePath(artifact.Path);
            if (!artifact.Path.StartsWith(prefix, StringComparison.Ordinal) || !paths.Add(artifact.Path))
                throw new DomainException("Invalid replacement path.");
        }
        return (this with { Artifacts = Artifacts.Where(a => !paths.Contains(a.Path)).ToArray() })
            .AddArtifacts(artifacts, prefix, stage);
    }

    public SoftwareProject SetReview(string review)
    {
        Require(ProjectStage.GreenVerified);
        if (string.IsNullOrWhiteSpace(review)) throw new DomainException("Review is required.");
        return this with { Review = review, Stage = ProjectStage.Reviewed };
    }
}

public sealed record SoftwareSuite(Guid Id, string Name)
{
    public static SoftwareSuite Create(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120) throw new DomainException("A suite name is required.");
        return new(Guid.NewGuid(), name.Trim());
    }
}

public sealed record AiIntegration(string Id, string BaseUrl, string Model, string SecretId,
    string Provider = "openai-compatible", string? ApiVersion = null, int? MaxInputTokens = null,
    int? MaxOutputTokens = null, double? InputPricePerMillion = null, double? OutputPricePerMillion = null, int MaxRetries = 0, bool NativeTools = false,
    string? EmbeddingModel = null, double? EmbeddingPricePerMillion = null, bool StreamingTools = false,
    string? TokenizerEncoding = null, string? EmbeddingTokenizerEncoding = null)
{
    public static bool ValidEncoding(string? value) => value is null or "cl100k_base" or "o200k_base" or "characters";
}
public sealed record RouteTarget(string IntegrationId);
public sealed record RoleProfile(string Id, string Instructions, string Task, RouteTarget[]? Targets = null,
    bool IncludeInDefaultSquads = true);
public sealed record SquadProfile(string Id, string Task, string[] RoleIds, int Rounds = 1);
public sealed record ProjectTeamProfile(string Kind, string CreatorRoleId, string[] ReviewerRoleIds,
    string ProjectManagerRoleId, int MaxRounds = 2, double MinimumScore = 7,
    Dictionary<string, double>? CriteriaTargets = null, double? MinimumReviewerAverage = null, int MinimumReviewerVotes = 0,
    string[]? ConsultantRoleIds = null, int MaxResearchRequests = 0,
    ProjectAcceptanceProfile? Acceptance = null, ProjectWorkBudget? Budget = null)
{
    // Read older settings without emitting the retired field.
    [JsonPropertyName("directorRoleId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyManagerRoleId { get => null; init { if (value is not null) ProjectManagerRoleId = value; } }
}
public sealed record ProjectAcceptanceProfile(string[] ReviewerRoleIds, string ProjectManagerRoleId,
    int MaxRounds = 2, double MinimumScore = 7, Dictionary<string, double>? CriteriaTargets = null,
    double? MinimumReviewerAverage = null, int MinimumReviewerVotes = 0);
public sealed record ProjectWorkBudget(int? MaxCalls = null, double? MaxCostUsd = null, int? MaxMinutes = null);
public sealed record FactorySettings(
    string Language, AiIntegration[] Integrations,
    Dictionary<string, RouteTarget[]> Routes, RoleProfile[] Roles, SquadProfile[]? Squads = null,
    string[]? CopilotDisabledTools = null, ProjectTeamProfile[]? ProjectTeamProfiles = null,
    ProjectTeamPreset[]? ProjectTeamPresets = null, Dictionary<string, string>? ProjectTeamDefaults = null,
    string? EmbeddingIntegrationId = null, bool UseSemanticContext = false)
{
    [JsonPropertyName("editorialProfiles"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ProjectTeamProfile[]? LegacyTeamProfiles { get => null; init { if (value is not null) ProjectTeamProfiles = value; } }
    public static readonly string[] Tasks = ["brainstorm", "analysis", "test-design", "implementation", "review", "copilot"];
    public static FactorySettings Default() => new("en", [],
        Tasks.ToDictionary(t => t, _ => Array.Empty<RouteTarget>()),
        [new("brainstormer", "Propose diverse feature ideas and identify assumptions.", "brainstorm"),
         new("functional-analyst", "Refine features into clear, testable requirements.", "analysis"),
         new("test-engineer", "Design tests before implementation.", "test-design"),
         new("developer", "Implement the approved design using DDD and TDD.", "implementation"),
         new("reviewer", "Review behavior, safety and test coverage.", "review"),
         SoftwareTeamCatalog.Roles[0].Profile()]);

    public void Validate()
    {
        if (Language is not ("en" or "it") || Integrations is null || Routes is null || Roles is null)
            throw new DomainException("Invalid settings.");
        if (CopilotDisabledTools is not null && (CopilotDisabledTools.Length > 100 ||
            CopilotDisabledTools.Any(string.IsNullOrWhiteSpace) || CopilotDisabledTools.Distinct().Count() != CopilotDisabledTools.Length))
            throw new DomainException("Invalid Copilot tool settings.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var integration in Integrations)
            if (integration is null || string.IsNullOrWhiteSpace(integration.Id) || !ids.Add(integration.Id) ||
                string.IsNullOrWhiteSpace(integration.Model) || string.IsNullOrWhiteSpace(integration.SecretId) ||
                integration.Provider is not ("openai-compatible" or "azure-openai" or "github-models") ||
                (integration.Provider == "azure-openai" && string.IsNullOrWhiteSpace(integration.ApiVersion)) ||
                (integration.EmbeddingModel is not null && (string.IsNullOrWhiteSpace(integration.EmbeddingModel) || integration.EmbeddingModel.Length > 200)) ||
                integration.EmbeddingPricePerMillion is double ep && (!double.IsFinite(ep) || ep is < 0 or > 100000) ||
                !AiIntegration.ValidEncoding(integration.TokenizerEncoding) || !AiIntegration.ValidEncoding(integration.EmbeddingTokenizerEncoding) ||
                integration.MaxRetries is < 0 or > 3 || integration.MaxInputTokens is <= 0 or > 10_000_000 || integration.MaxOutputTokens is <= 0 or > 1_000_000 ||
                integration.InputPricePerMillion is double ip && (!double.IsFinite(ip) || ip is < 0 or > 100_000) ||
                integration.OutputPricePerMillion is double op && (!double.IsFinite(op) || op is < 0 or > 100_000) ||
                !Uri.TryCreate(integration.BaseUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
                uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
                throw new DomainException("Integrations require unique IDs, HTTPS URLs, models and secret IDs.");
        if (EmbeddingIntegrationId is not null && !Integrations.Any(i => i.Id == EmbeddingIntegrationId && !string.IsNullOrWhiteSpace(i.EmbeddingModel)))
            throw new DomainException("Select an integration with an embedding model.");
        if (UseSemanticContext && EmbeddingIntegrationId is null) throw new DomainException("Semantic context requires an embedding integration.");
        foreach (var (task, targets) in Routes)
            if (!Tasks.Contains(task) || targets is null || targets.Any(t => t is null || !ids.Contains(t.IntegrationId)))
                throw new DomainException("Routes must reference existing integrations and known tasks.");
        if (Roles.Any(r => r is null || string.IsNullOrWhiteSpace(r.Id) || string.IsNullOrWhiteSpace(r.Instructions) ||
            !Tasks.Contains(r.Task) || (r.Targets is not null && r.Targets.Any(t => t is null || !ids.Contains(t.IntegrationId)))) ||
            Roles.Select(r => r.Id).Distinct().Count() != Roles.Length)
            throw new DomainException("Roles must have unique IDs, instructions and known tasks.");
        var squads = Squads ?? [];
        if (squads.Length > Tasks.Length || squads.Any(s => s is null || string.IsNullOrWhiteSpace(s.Id) ||
            !Tasks.Contains(s.Task) || s.Rounds is < 1 or > 3 || s.RoleIds is null || s.RoleIds.Length is < 1 or > 12 ||
            s.RoleIds.Distinct().Count() != s.RoleIds.Length ||
            s.RoleIds.Any(id => !Roles.Any(r => r.Id == id && r.Task == s.Task))) ||
            squads.Select(s => s.Id).Distinct().Count() != squads.Length ||
            squads.Select(s => s.Task).Distinct().Count() != squads.Length)
            throw new DomainException("Squads require unique IDs and tasks, matching roles and one to three rounds.");
        var profiles = ProjectTeamProfiles ?? [];
        if (profiles.Length > 5 || profiles.Any(p => p is null ||
            !new[] { "design", "scaffold", "tests", "code", "review" }.Contains(p.Kind) ||
            !Roles.Any(r => r.Id == p.CreatorRoleId) || !Roles.Any(r => r.Id == p.ProjectManagerRoleId) ||
            p.ReviewerRoleIds is null || p.ReviewerRoleIds.Length is < 1 or > 6 ||
            p.ReviewerRoleIds.Distinct().Count() != p.ReviewerRoleIds.Length ||
            p.ReviewerRoleIds.Any(id => !Roles.Any(r => r.Id == id)) ||
            (p.CriteriaTargets?.Count ?? 0) > 20 || (p.CriteriaTargets ?? new()).Any(c =>
                string.IsNullOrWhiteSpace(c.Key) || c.Key.Length > 80 || !double.IsFinite(c.Value) || c.Value is < 0 or > 10) ||
            p.MinimumReviewerAverage is double average && (!double.IsFinite(average) || average is < 0 or > 10) ||
            p.MinimumReviewerVotes < 0 || p.MinimumReviewerVotes > p.ReviewerRoleIds.Length ||
            (p.MinimumReviewerVotes > 0 && p.MinimumReviewerAverage is null) ||
            (p.ConsultantRoleIds?.Length ?? 0) > 6 ||
            (p.ConsultantRoleIds ?? []).Distinct().Count() != (p.ConsultantRoleIds?.Length ?? 0) ||
            (p.ConsultantRoleIds ?? []).Any(id => !Roles.Any(r => r.Id == id)) ||
            p.MaxResearchRequests is < 0 or > 3 ||
            p.MaxRounds is < 1 or > 5 || !double.IsFinite(p.MinimumScore) || p.MinimumScore is < 0 or > 10) ||
            profiles.Select(p => p.Kind).Distinct().Count() != profiles.Length)
            throw new DomainException("Project team profiles require valid roles, unique kinds, one to five rounds and a score from 0 to 10.");
        foreach (var profile in profiles)
        {
            if (profile.Budget is { } budget && (budget.MaxCalls is < 1 or > 1000 ||
                budget.MaxCostUsd is double cost && (!double.IsFinite(cost) || cost <= 0 || cost > 100000) ||
                budget.MaxMinutes is < 1 or > 1440))
                throw new DomainException("Invalid project team budget.");
            if (profile.Acceptance is not { } a) continue;
            if (a.ReviewerRoleIds is null || a.ReviewerRoleIds.Length > 6 ||
                a.ReviewerRoleIds.Distinct().Count() != a.ReviewerRoleIds.Length ||
                a.ReviewerRoleIds.Any(id => !Roles.Any(r => r.Id == id)) ||
                !Roles.Any(r => r.Id == a.ProjectManagerRoleId) || a.MaxRounds is < 1 or > 5 ||
                !double.IsFinite(a.MinimumScore) || a.MinimumScore is < 0 or > 10 ||
                a.MinimumReviewerVotes < 0 || a.MinimumReviewerVotes > a.ReviewerRoleIds.Length ||
                a.MinimumReviewerAverage is double avg && (!double.IsFinite(avg) || avg is < 0 or > 10) ||
                (a.MinimumReviewerVotes > 0 && a.MinimumReviewerAverage is null) ||
                (a.ReviewerRoleIds.Length == 0 && (a.MinimumReviewerAverage.HasValue || (a.CriteriaTargets?.Count ?? 0) > 0)) ||
                (a.CriteriaTargets?.Count ?? 0) > 20 || (a.CriteriaTargets ?? new()).Any(c =>
                    string.IsNullOrWhiteSpace(c.Key) || c.Key.Length > 80 || !double.IsFinite(c.Value) || c.Value is < 0 or > 10))
                throw new DomainException("Invalid acceptance team or thresholds.");
        }
        if (ProjectTeamPresets is not null || ProjectTeamDefaults is not null) ProjectTeamPresetRules.Validate(this);
    }
}
