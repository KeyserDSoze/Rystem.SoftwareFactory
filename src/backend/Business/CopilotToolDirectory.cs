using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Factory.Business;

// A directory is local to one turn. Discovery never expands the caller's
// permissions, and a fresh turn starts with the current page again.
public sealed class CopilotToolDirectory
{
    private static readonly Dictionary<string, string[]> Subjects = new()
    {
        ["projects"] = ["projects", "progetti", "progetto"],
        ["project"] = ["project", "progetto", "design", "disegno", "features", "funzionalità", "files", "file", "codice", "autopilot", "annotations", "comments", "commenti", "annotazioni", "review", "stakeholders", "personas", "utenti", "stakeholder", "portatori", "guidance", "guida", "istruzioni", "preset", "squadre"],
        ["suites"] = ["suites", "suite", "gruppi"],
        ["quality"] = ["quality", "qualità", "tests", "test", "verification", "verifica", "copertura"],
        ["settings"] = ["settings", "impostazioni", "routes", "routing", "modelli", "models", "costs", "costi", "usage", "consumi", "budget"],
        ["teams"] = ["teams", "team", "squad", "squadra", "ruoli", "roles", "analisti", "preset", "defaults"]
    };
    private readonly CopilotTool[] allowed;
    private readonly HashSet<string> visible;

    public CopilotToolDirectory(string page, CopilotTool[] allowed)
    {
        var contract = CopilotPages.Get(page);
        this.allowed = allowed;
        visible = allowed.Where(t => contract.PreferredTools.Contains(t.Id) ||
            t.Id is "list_projects" or "list_suites").Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
    }

    public CopilotTool[] Visible => allowed.Where(t => visible.Contains(t.Id)).ToArray();
    public bool CanUse(string id) => visible.Contains(id);

    private static string[] Words(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var plain = new string(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        return Regex.Matches(plain.ToLowerInvariant(), @"[\p{L}\p{N}]+").Select(m => m.Value).Distinct().ToArray();
    }

    public CopilotTool[] Discover(string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > 500) return [];
        var words = Words(query);
        if (words.Length == 0) return [];
        var pages = CopilotPages.All.Where(p => Subjects[p.Id].SelectMany(Words).Intersect(words).Any())
            .Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var results = allowed.Select(t =>
        {
            var name = Words(t.Id);
            var description = Words(t.Description);
            var pageMatch = CopilotPages.All.Any(p => pages.Contains(p.Id) && p.PreferredTools.Contains(t.Id));
            var score = (name.Intersect(words).Count() * 5) + (description.Intersect(words).Count() * 2) +
                (pageMatch ? 3 : 0) + (string.Equals(query.Trim(), t.Id, StringComparison.OrdinalIgnoreCase) ? 20 : 0);
            return (Tool: t, Score: score);
        }).Where(x => x.Score > 0).OrderByDescending(x => x.Score).ThenBy(x => x.Tool.Id, StringComparer.Ordinal)
            .Take(12).Select(x => x.Tool).ToArray();
        foreach (var tool in results) visible.Add(tool.Id);
        return results;
    }

    public static CopilotTool DiscoveryTool => new("tools_of", "directory",
        "Discover additional enabled tools by page or subject in English or Italian.", "{\"query\":\"quality or project files\"}");
}
