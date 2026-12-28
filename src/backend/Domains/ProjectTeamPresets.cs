using System.Text.RegularExpressions;

namespace Factory.Domains;

public sealed record ProjectTeamPatch(
    string? CreatorRoleId = null, string[]? ReviewerRoleIds = null, string? ProjectManagerRoleId = null,
    int? MaxRounds = null, double? MinimumScore = null, Dictionary<string, double>? CriteriaTargets = null,
    double? MinimumReviewerAverage = null, int? MinimumReviewerVotes = null,
    string[]? ConsultantRoleIds = null, int? MaxResearchRequests = null, bool ClearReviewerAverage = false,
    ProjectAcceptanceProfile? Acceptance = null, bool ClearAcceptance = false,
    ProjectWorkBudget? Budget = null, bool ClearBudget = false)
{
    public ProjectTeamProfile Apply(ProjectTeamProfile p) => p with
    {
        CreatorRoleId = CreatorRoleId ?? p.CreatorRoleId,
        ReviewerRoleIds = ReviewerRoleIds ?? p.ReviewerRoleIds,
        ProjectManagerRoleId = ProjectManagerRoleId ?? p.ProjectManagerRoleId,
        MaxRounds = MaxRounds ?? p.MaxRounds,
        MinimumScore = MinimumScore ?? p.MinimumScore,
        CriteriaTargets = CriteriaTargets ?? p.CriteriaTargets,
        MinimumReviewerAverage = ClearReviewerAverage ? null : MinimumReviewerAverage ?? p.MinimumReviewerAverage,
        MinimumReviewerVotes = MinimumReviewerVotes ?? p.MinimumReviewerVotes,
        ConsultantRoleIds = ConsultantRoleIds ?? p.ConsultantRoleIds,
        MaxResearchRequests = MaxResearchRequests ?? p.MaxResearchRequests,
        Acceptance = ClearAcceptance ? null : Acceptance ?? p.Acceptance,
        Budget = ClearBudget ? null : Budget ?? p.Budget
    };
}

public sealed record ProjectTeamPreset(string Id, string Name, string Kind, string? BaseId, ProjectTeamPatch Overrides);

public static class ProjectTeamPresetRules
{
    public static readonly string[] Kinds = ["design", "scaffold", "tests", "code", "review"];

    public static ProjectTeamProfile? Resolve(FactorySettings settings, string kind, string? selectedId = null)
    {
        if (!Kinds.Contains(kind)) throw new DomainException("Unknown project team activity.");
        var id = selectedId ?? settings.ProjectTeamDefaults?.GetValueOrDefault(kind);
        if (id is null) return settings.ProjectTeamProfiles?.FirstOrDefault(p => p.Kind == kind);
        var presets = settings.ProjectTeamPresets ?? [];
        var chain = new List<ProjectTeamPreset>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (id is not null)
        {
            if (!seen.Add(id) || seen.Count > 12) throw new DomainException("Team preset inheritance has a cycle or exceeds 12 levels.");
            var preset = presets.FirstOrDefault(p => p is not null && p.Id == id && p.Kind == kind)
                ?? throw new DomainException("Team preset is missing or belongs to another activity: " + id);
            if (preset.Overrides is null) throw new DomainException("Team preset overrides are required.");
            if (preset.Overrides.ClearAcceptance && preset.Overrides.Acceptance is not null ||
                preset.Overrides.ClearBudget && preset.Overrides.Budget is not null)
                throw new DomainException("Choose a team or budget override, or clear it.");
            if (preset.Overrides.ClearReviewerAverage && preset.Overrides.MinimumReviewerAverage.HasValue)
                throw new DomainException("Choose a reviewer average or clear it.");
            chain.Add(preset); id = preset.BaseId;
        }
        var result = new ProjectTeamProfile(kind, "", [], "");
        foreach (var preset in chain.AsEnumerable().Reverse()) result = preset.Overrides.Apply(result);
        // Reuse the same role and threshold validation as direct team assignments.
        (settings with { ProjectTeamPresets = null, ProjectTeamDefaults = null, ProjectTeamProfiles = [result] }).Validate();
        return result;
    }

    public static void Validate(FactorySettings settings)
    {
        var presets = settings.ProjectTeamPresets ?? [];
        var defaults = settings.ProjectTeamDefaults ?? new();
        if (presets.Length > 100 || presets.Any(p => p is null || string.IsNullOrWhiteSpace(p.Id) ||
            !Regex.IsMatch(p.Id, "^[a-z0-9]+(?:-[a-z0-9]+)*$") || p.Id.Length > 80 ||
            string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 120 || !Kinds.Contains(p.Kind) ||
            p.Overrides is null || (p.BaseId is not null && string.IsNullOrWhiteSpace(p.BaseId))) ||
            presets.Select(p => p.Id).Distinct().Count() != presets.Length ||
            defaults.Any(kv => !Kinds.Contains(kv.Key) || string.IsNullOrWhiteSpace(kv.Value)))
            throw new DomainException("Team presets require unique IDs, names and valid activities.");
        foreach (var preset in presets) Resolve(settings, preset.Kind, preset.Id);
        foreach (var (kind, id) in defaults) Resolve(settings, kind, id);
    }
}
