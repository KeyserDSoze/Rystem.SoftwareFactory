using Factory.Domains;
using System.Text.Json;

namespace Factory.Business;

public static class ArtifactWork
{
    public static bool Supports(string kind) => kind is "scaffold" or "tests" or "code";

    public static bool Matches(string kind, string path)
    {
        if (RepositoryReferences.Sensitive(path)) return false;
        bool source = path.StartsWith("src/", StringComparison.Ordinal);
        bool test = path.StartsWith("tests/", StringComparison.Ordinal);
        bool projectFile = source && (path.EndsWith(".csproj", StringComparison.Ordinal) ||
            path.EndsWith("/package.json", StringComparison.Ordinal) || path.EndsWith(".slnx", StringComparison.Ordinal));
        return kind switch
        {
            "scaffold" => !test && (!source || projectFile),
            "tests" => test,
            "code" => source && !projectFile,
            _ => false
        };
    }

    public static Artifact[] Select(SoftwareProject project, string kind, string[]? paths)
    {
        if (!Supports(kind) || paths is null || paths.Length is < 1 or > 12 ||
            paths.Any(string.IsNullOrWhiteSpace) || paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Length)
            throw new DomainException("Select 1–12 distinct existing artifact paths.");
        var selected = new List<Artifact>();
        foreach (var path in paths)
        {
            Artifact.ValidatePath(path);
            var file = project.Artifacts.FirstOrDefault(a => a.Path == path);
            if (file is null || !Matches(kind, path)) throw new DomainException("Select existing paths in the requested deliverable.");
            selected.Add(file);
        }
        var result = selected.OrderBy(a => a.Path, StringComparer.Ordinal).ToArray();
        if (JsonSerializer.Serialize(result).Length > 200_000) throw new DomainException("The selected files exceed the work size limit.");
        return result;
    }

    public static Artifact[] ValidateCandidate(SoftwareProject project, string kind, string mode, string[]? paths, Artifact[]? candidate)
    {
        var before = Select(project, kind, paths).ToDictionary(a => a.Path, StringComparer.Ordinal);
        if (candidate is null || candidate.Length != before.Count ||
            candidate.Any(a => a is null || a.Path is null || a.Content is null || a.Content.Length > 1_000_000 ||
                !before.ContainsKey(a.Path)) || candidate.Select(a => a.Path).Distinct(StringComparer.Ordinal).Count() != before.Count)
            throw new DomainException("Return exactly the selected artifact paths.");
        bool changed = false;
        foreach (var file in candidate)
        {
            var original = before[file.Path].Content;
            if (file.Content == original) continue;
            if (string.IsNullOrWhiteSpace(file.Content)) throw new DomainException("Artifact work cannot erase a file.");
            if (kind == "tests")
                foreach (System.Text.RegularExpressions.Match marker in System.Text.RegularExpressions.Regex.Matches(original, @"\[flow:[^\]\r\n]+\]"))
                    if (!file.Content.Contains(marker.Value, StringComparison.Ordinal))
                        throw new DomainException("Test changes must preserve existing flow markers.");
            if (mode == "complete" && (!file.Content.StartsWith(original, StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(file.Content[original.Length..])))
                throw new DomainException("Completion may only append content to selected files.");
            changed = true;
        }
        if (!changed) throw new DomainException("Artifact work must change at least one selected file.");
        return candidate.Where(a => a.Content != before[a.Path].Content).ToArray();
    }
}
