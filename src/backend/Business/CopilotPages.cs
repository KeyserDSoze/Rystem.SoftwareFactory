using Factory.Domains;

namespace Factory.Business;

public sealed record CopilotPage(string Id, string[] PreferredTools, string[] SuggestionsEn, string[] SuggestionsIt);

public static class CopilotPages
{
    private static readonly CopilotPage[] Pages =
    [
        new("projects", ["list_projects", "list_suites"], ["Summarize my projects", "Which projects need attention?"],
            ["Riassumi i miei progetti", "Quali progetti richiedono attenzione?"]),
        new("project", ["project_summary", "feature_plan", "project_flows", "search_project", "read_artifact", "propose_feature",
            "propose_design", "propose_artifacts", "autopilot_status", "research_notes", "semantic_search", "project_team_plan", "project_versions", "propose_platforms",
            "list_files", "feature_details", "compare_version", "version_review", "propose_file_regeneration", "decision_memory", "project_work_runs", "context_budget", "propose_approval",
            "project_evaluation_criteria", "project_manager_decisions", "propose_project_decision", "autopilot_preferences", "propose_autopilot_preferences",
            "project_annotations", "propose_annotation", "propose_annotation_status", "propose_annotation_statuses", "project_stakeholders", "propose_stakeholders", "project_guidance", "propose_guidance", "autopilot_plan", "project_team_selection", "propose_project_team"],
            ["Explain the feature dependencies", "Propose a change to this design", "Compare saved revisions"],
            ["Spiega le dipendenze delle funzionalità", "Proponi una modifica al disegno", "Confronta le revisioni salvate"]),
        new("suites", ["list_suites", "list_projects"], ["Summarize the software suites", "List related projects"],
            ["Riassumi le suite software", "Elenca i progetti correlati"]),
        new("quality", ["verification_results", "project_flows", "feature_plan"],
            ["Explain the latest verification results", "Which flows lack test coverage?"],
            ["Spiega gli ultimi risultati dei test", "Quali flussi non hanno copertura?"]),
        new("settings", ["app_settings", "ai_usage_insights", "ai_routing", "team_plan", "propose_routes", "propose_team", "team_preset_catalog", "propose_team_presets"], ["Explain the AI routes", "Summarize AI costs this month", "Propose a routing change"],
            ["Spiega i percorsi AI", "Riassumi i costi AI di questo mese", "Proponi una modifica al routing"]),
        new("teams", ["app_settings", "ai_usage_insights", "ai_routing", "team_plan", "propose_team", "propose_routes", "team_preset_catalog", "propose_team_presets"], ["Explain the current team lineup", "Propose a new squad"],
            ["Spiega la squadra attuale", "Proponi una nuova squadra"])
    ];

    public static CopilotPage Get(string id) => Pages.FirstOrDefault(p => p.Id == id)
        ?? throw new DomainException("Unknown Copilot page.");

    public static IReadOnlyList<CopilotPage> All => Pages;
}
