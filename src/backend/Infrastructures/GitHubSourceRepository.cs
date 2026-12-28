using Factory.Business;
using Factory.Domains;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Factory.Infrastructures;

public sealed class GitHubSourceRepository(IHttpClientFactory clients, IConfiguration config, IOAuthConnections? oauth = null) : ISourceRepository
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static string RefPath(string branch) => string.Join("/", branch.Split('/').Select(Uri.EscapeDataString));

    private async Task<JsonElement> Send(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var token = (oauth is null ? null : await oauth.AccessToken("github", ct)) ?? config["GitHub:Token"] ?? config["Replicas:github:Token"];
        if (string.IsNullOrWhiteSpace(token)) throw new DomainException("Configure GitHub__Token on the API server.");
        using var request = new HttpRequestMessage(method, "https://api.github.com" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd("Rystem-SoftwareFactory");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        if (body is not null) request.Content = JsonContent.Create(body);
        using var response = await clients.CreateClient("github-source").SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
            throw new ExternalServiceException($"GitHub request failed ({(int)response.StatusCode}). Check repository access and branch names.");
        const int max = 16_000_000;
        if (response.Content.Headers.ContentLength > max) throw new ExternalServiceException("GitHub response exceeds the size limit.");
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int n;
        while ((n = await stream.ReadAsync(chunk, ct)) != 0)
        {
            if (buffer.Length + n > max) throw new ExternalServiceException("GitHub response exceeds the size limit.");
            buffer.Write(chunk, 0, n);
        }
        try
        {
            using var json = JsonDocument.Parse(buffer.ToArray());
            return json.RootElement.Clone();
        }
        catch (JsonException) { throw new ExternalServiceException("GitHub returned an invalid response."); }
    }

    private static string String(JsonElement e, string key) =>
        e.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is string s
            ? s : throw new ExternalServiceException("GitHub returned an incomplete response.");

    private async Task<string> Head(string repo, string branch, CancellationToken ct) =>
        String((await Send(HttpMethod.Get, $"/repos/{repo}/git/ref/heads/{RefPath(branch)}", null, ct)).GetProperty("object"), "sha");

    public async Task<RepositorySnapshot> Read(string repository, string branch, CancellationToken ct)
    {
        RepositoryReferences.Validate(repository, branch);
        var head = await Head(repository, branch, ct);
        var commit = await Send(HttpMethod.Get, $"/repos/{repository}/git/commits/{head}", null, ct);
        var treeSha = String(commit.GetProperty("tree"), "sha");
        var tree = await Send(HttpMethod.Get, $"/repos/{repository}/git/trees/{treeSha}?recursive=1", null, ct);
        if (tree.TryGetProperty("truncated", out var truncated) && truncated.GetBoolean())
            throw new DomainException("The repository tree is too large to import.");
        var entries = tree.GetProperty("tree").EnumerateArray().ToArray();
        if (entries.Length > 10000) throw new DomainException("The repository tree is too large to import.");
        var files = new List<Artifact>();
        var skipped = new List<string>();
        var modes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var item in entries)
        {
            if (String(item, "type") == "tree") continue;
            var path = String(item, "path");
            var mode = String(item, "mode");
            var size = item.TryGetProperty("size", out var length) ? length.GetInt64() : 0;
            try { Artifact.ValidatePath(path); }
            catch (DomainException) { skipped.Add(path); continue; }
            if (String(item, "type") != "blob" || mode is not ("100644" or "100755") ||
                RepositoryReferences.Sensitive(path) || size > 1_000_000 || files.Count >= 500 || !seen.Add(path))
            { skipped.Add(path); continue; }
            var blob = await Send(HttpMethod.Get, $"/repos/{repository}/git/blobs/{String(item, "sha")}", null, ct);
            if (String(blob, "encoding") != "base64") { skipped.Add(path); continue; }
            byte[] bytes;
            string content;
            try
            {
                bytes = Convert.FromBase64String(String(blob, "content"));
                if (bytes.Length > 1_000_000 || bytes.Contains((byte)0)) { skipped.Add(path); continue; }
                content = Utf8.GetString(bytes);
            }
            catch (Exception ex) when (ex is FormatException or DecoderFallbackException)
            { skipped.Add(path); continue; }
            total += bytes.Length;
            if (total > 10_000_000) throw new DomainException("The text repository exceeds the 10 MB import limit.");
            files.Add(new(path, content));
            modes[path] = mode;
        }
        return new(head, files.ToArray(), skipped.ToArray(), modes);
    }

    public async Task<RepositoryPublication> Publish(RepositorySource source, Artifact[] artifacts, string branch,
        bool pullRequest, CancellationToken ct)
    {
        RepositoryReferences.Validate(source.Repository, branch);
        if (branch == source.Branch || artifacts.Length is < 1 or > 1000)
            throw new DomainException("Choose a new branch and a bounded set of changes.");
        var repo = source.Repository;
        if (await Head(repo, source.Branch, ct) != source.Commit)
            throw new DomainException("The source branch changed. Import the latest revision before publishing.");
        foreach (var file in artifacts)
        {
            Artifact.ValidatePath(file.Path);
            if (RepositoryReferences.Sensitive(file.Path) || RepositoryReferences.Protected(file.Path) ||
                source.Skipped.Contains(file.Path, StringComparer.OrdinalIgnoreCase) || file.Content.Length > 1_000_000)
                throw new DomainException("A change targets a protected or excluded file.");
        }
        var commit = await Send(HttpMethod.Get, $"/repos/{repo}/git/commits/{source.Commit}", null, ct);
        var baseTree = String(commit.GetProperty("tree"), "sha");
        var entries = new List<object>();
        foreach (var file in artifacts)
        {
            var blob = await Send(HttpMethod.Post, $"/repos/{repo}/git/blobs",
                new { content = Convert.ToBase64String(Utf8.GetBytes(file.Content)), encoding = "base64" }, ct);
            var mode = source.Modes?.GetValueOrDefault(file.Path) ?? (file.Path.EndsWith(".sh", StringComparison.Ordinal) ? "100755" : "100644");
            entries.Add(new { path = file.Path, mode, type = "blob", sha = String(blob, "sha") });
        }
        var tree = await Send(HttpMethod.Post, $"/repos/{repo}/git/trees", new { base_tree = baseTree, tree = entries }, ct);
        var created = await Send(HttpMethod.Post, $"/repos/{repo}/git/commits",
            new { message = "Apply Software Factory changes", tree = String(tree, "sha"), parents = new[] { source.Commit } }, ct);
        var sha = String(created, "sha");
        await Send(HttpMethod.Post, $"/repos/{repo}/git/refs", new { @ref = "refs/heads/" + branch, sha }, ct);
        if (!pullRequest) return new(branch, sha, null);
        try
        {
            var pr = await Send(HttpMethod.Post, $"/repos/{repo}/pulls", new {
                title = "Software Factory changes", head = branch, @base = source.Branch,
                body = "Generated changes with recorded verification evidence. Review before merging."
            }, ct);
            return new(branch, sha, String(pr, "html_url"));
        }
        catch (ExternalServiceException)
        {
            throw new ExternalServiceException("The branch was created but the pull request failed. Open the pull request manually from the published branch.");
        }
    }
}
