using Factory.Domains;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Factory.Business;

public sealed record RepositorySnapshot(string Commit, Artifact[] Artifacts, string[] Skipped, Dictionary<string, string>? Modes = null);
public sealed record RepositoryPublication(string Branch, string Commit, string? PullRequestUrl);
public interface ISourceRepository
{
    Task<RepositorySnapshot> Read(string repository, string branch, CancellationToken ct);
    Task<RepositoryPublication> Publish(RepositorySource source, Artifact[] artifacts, string branch, bool pullRequest, CancellationToken ct);
}

public static class RepositoryReferences
{
    public static void Validate(string repository, string branch)
    {
        if (string.IsNullOrEmpty(repository) || !Regex.IsMatch(repository, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$") ||
            repository.Split('/').Any(s => s is "." or "..") || repository.Length > 200 ||
            string.IsNullOrEmpty(branch) || branch.Length > 150 ||
            !Regex.IsMatch(branch, @"^[A-Za-z0-9_-]+(?:[./][A-Za-z0-9_-]+)*$") || branch.EndsWith(".lock", StringComparison.OrdinalIgnoreCase))
            throw new DomainException("Use a valid owner/repository and branch name.");
    }

    public static string Hash(string content) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    public static bool Sensitive(string path)
    {
        var parts = path.Split('/');
        var name = parts[^1].ToLowerInvariant();
        return parts.Any(p => p.Equals(".git", StringComparison.OrdinalIgnoreCase)) ||
            (name.StartsWith(".env", StringComparison.Ordinal) && name != ".env.example") || name is "id_rsa" or "id_ed25519" or "credentials.json" ||
            new[] { ".pem", ".key", ".pfx", ".p12" }.Any(name.EndsWith);
    }
    public static bool Protected(string path) => path.StartsWith(".github/", StringComparison.OrdinalIgnoreCase) ||
        path.Equals(".gitmodules", StringComparison.OrdinalIgnoreCase) ||
        path.Equals(".gitattributes", StringComparison.OrdinalIgnoreCase);
}

public sealed class RepositoryWorkflow(IDocumentStore store, FactoryService factory, ISourceRepository repository)
{
    public async Task<Stored<SoftwareProject>> Import(string name, string brief, Guid? suiteId, string[]? platforms,
        string target, string branch, CancellationToken ct)
    {
        RepositoryReferences.Validate(target, branch);
        if (suiteId is not null && await store.Get<SoftwareSuite>("suite", suiteId.ToString()!, ct) is null)
            throw new DomainException("Suite not found.");
        var project = SoftwareProject.Create(Guid.NewGuid(), name, brief, suiteId, platforms);
        var snapshot = await repository.Read(target, branch, ct);
        var baseline = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in snapshot.Artifacts)
        {
            Artifact.ValidatePath(file.Path);
            if (RepositoryReferences.Sensitive(file.Path) || file.Content.Length > 1_000_000 ||
                !baseline.TryAdd(file.Path, RepositoryReferences.Hash(file.Content)))
                throw new DomainException("The repository contains an invalid imported file.");
        }
        project = project with { Artifacts = snapshot.Artifacts,
            Repository = new(target, branch, snapshot.Commit, baseline, snapshot.Skipped, snapshot.Modes) };
        return new(project, await store.Save("project", project.Id.ToString(), project, 0, ct));
    }

    public async Task<RepositoryPublication> Publish(Guid id, long revision, string branch, bool pullRequest, CancellationToken ct)
    {
        var project = await factory.Project(id, ct);
        if (project.Revision != revision) throw new ConcurrencyException();
        var p = project.Value;
        if (p.Stage != ProjectStage.Reviewed || p.Green?.Passed != true || p.Repository is null)
            throw new DomainException("A linked, reviewed project with passing tests is required.");
        RepositoryReferences.Validate(p.Repository.Repository, branch);
        if (branch == p.Repository.Branch) throw new DomainException("Publish to a new branch.");
        var changed = p.Artifacts.Where(a => !p.Repository.Baseline.TryGetValue(a.Path, out var hash) ||
            hash != RepositoryReferences.Hash(a.Content)).ToArray();
        if (changed.Length == 0 || changed.Any(a => RepositoryReferences.Sensitive(a.Path) || RepositoryReferences.Protected(a.Path) ||
            p.Repository.Skipped.Contains(a.Path, StringComparer.OrdinalIgnoreCase)))
            throw new DomainException("No publishable changes, or changes affect protected or sensitive files.");
        return await repository.Publish(p.Repository, changed, branch, pullRequest, ct);
    }
}
