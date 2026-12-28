using Factory.Domains;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Factory.Business;

public sealed class SemanticProviderException(string message) : Exception(message);

public interface IEmbeddingRouter
{
    Task<double[][]> Embed(FactorySettings settings, string[] texts, CancellationToken ct);
}
public sealed record SemanticChunk(string Path, int Offset, string Text, double[] Vector);
public sealed record SemanticIndexDocument(Guid ProjectId, long ProjectRevision, string ModelKey,
    DateTimeOffset CreatedAt, SemanticChunk[] Chunks, bool Truncated);
public sealed record SemanticStatus(bool Exists, bool Fresh, int Chunks, bool Truncated, long? ProjectRevision);
public sealed record SemanticHit(Guid ProjectId, string Path, int Offset, string Snippet, double Score);
public sealed record SemanticResults(SemanticHit[] Hits, Guid[] MissingOrStale);
public sealed record SemanticQueryVector(string Key, DateTimeOffset At, double[] Vector);

public sealed class SemanticIndex(IDocumentStore store, FactoryService factory, IEmbeddingRouter embeddings)
{
    private static string ModelKey(FactorySettings settings)
    {
        var i = settings.Integrations.FirstOrDefault(x => x.Id == settings.EmbeddingIntegrationId && !string.IsNullOrWhiteSpace(x.EmbeddingModel))
            ?? throw new DomainException("Configure an embedding integration first.");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(i.Id + "\n" + i.BaseUrl + "\n" + i.Provider + "\n" + i.EmbeddingModel + "\n" + i.ApiVersion)));
    }
    private static bool Eligible(string path)
    {
        if (path.Length > 240 || path.Split('/').Any(s => s.StartsWith('.') || s.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("credential", StringComparison.OrdinalIgnoreCase) || s.Contains("private", StringComparison.OrdinalIgnoreCase) || s.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("token", StringComparison.OrdinalIgnoreCase) || s.Contains("appsettings", StringComparison.OrdinalIgnoreCase))) return false;
        return Regex.IsMatch(path, @"^(src|tests|specs|docs|guides|adr)/.+\.(cs|tsx?|jsx?|py|java|swift|kt|cpp|h|md|json|ya?ml|sql|rs|go)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) &&
            !Regex.IsMatch(path, @"(\.env|\.pem|\.key|\.pfx|\.p12|settings\.local|appsettings.*local)", RegexOptions.IgnoreCase);
    }
    public static double Similarity(double[] a, double[] b)
    {
        if (a.Length == 0 || a.Length != b.Length) return -1;
        double dot = 0, aa = 0, bb = 0;
        for (int i = 0; i < a.Length; i++) { dot += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; }
        return aa == 0 || bb == 0 || !double.IsFinite(dot) || !double.IsFinite(aa) || !double.IsFinite(bb) ? -1 : Math.Clamp(dot / Math.Sqrt(aa * bb), -1, 1);
    }
    private static void ValidateVectors(double[][] vectors, int count)
    {
        if (vectors.Length != count || vectors.Length == 0 || vectors[0].Length is < 1 or > 4096 ||
            vectors.Any(v => v.Length != vectors[0].Length || v.Any(n => !double.IsFinite(n)) || Similarity(v, v) < 0))
            throw new DomainException("The embedding provider returned invalid vectors.");
    }
    public async Task<SemanticStatus> Status(Guid id, CancellationToken ct)
    {
        var p = await factory.Project(id, ct); var index = await store.Get<SemanticIndexDocument>("semantic-index", id.ToString(), ct);
        if (index is null) return new(false, false, 0, false, null);
        var settings = (await factory.Settings(ct)).Value;
        bool fresh = settings.EmbeddingIntegrationId is not null && index.Value.ProjectRevision == p.Revision && index.Value.ModelKey == ModelKey(settings);
        return new(true, fresh, index.Value.Chunks.Length, index.Value.Truncated, index.Value.ProjectRevision);
    }
    public async Task<SemanticStatus> Build(Guid id, long revision, CancellationToken ct)
    {
        var project = await factory.Project(id, ct);
        if (project.Revision != revision) throw new ConcurrencyException();
        var settings = (await factory.Settings(ct)).Value; var key = ModelKey(settings);
        var previous = await store.Get<SemanticIndexDocument>("semantic-index", id.ToString(), ct);
        var pieces = new List<(string Path, int Offset, string Text)>(); bool truncated = false;
        foreach (var file in project.Value.Artifacts.Where(a => Eligible(a.Path)).OrderBy(a => a.Path, StringComparer.Ordinal))
        {
            for (int offset = 0; offset < file.Content.Length; offset += 1200)
            {
                if (pieces.Count >= 300) { truncated = true; break; }
                pieces.Add((file.Path, offset, file.Content.Substring(offset, Math.Min(1400, file.Content.Length - offset))));
                if (offset + 1400 >= file.Content.Length) break;
            }
            if (truncated) break;
        }
        var chunks = new List<SemanticChunk>(); int dimension = 0;
        foreach (var batch in pieces.Chunk(16))
        {
            var vectors = await embeddings.Embed(settings, batch.Select(p => p.Path + "\n" + p.Text).ToArray(), ct);
            ValidateVectors(vectors, batch.Length);
            dimension = dimension == 0 ? vectors[0].Length : dimension;
            if (dimension != vectors[0].Length) throw new DomainException("Embedding dimensions changed during indexing.");
            chunks.AddRange(batch.Select((p, i) => new SemanticChunk(p.Path, p.Offset, p.Text, vectors[i])));
        }
        if ((await factory.Project(id, ct)).Revision != revision || ModelKey((await factory.Settings(ct)).Value) != key)
            throw new ConcurrencyException();
        await store.Save("semantic-index", id.ToString(), new SemanticIndexDocument(id, revision, key, DateTimeOffset.UtcNow, [.. chunks], truncated),
            previous?.Revision ?? 0, ct);
        return new(true, true, chunks.Count, truncated, revision);
    }
    public async Task<SemanticResults> Search(Guid id, string query, bool includeSuite, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > 1000) throw new DomainException("Enter a query of at most 1000 characters.");
        var project = await factory.Project(id, ct); var settings = (await factory.Settings(ct)).Value; var key = ModelKey(settings);
        var projects = new List<Stored<SoftwareProject>> { project };
        if (includeSuite && project.Value.SuiteId is Guid suite)
            projects.AddRange((await factory.Projects(ct)).Where(p => p.Value.Id != id && p.Value.SuiteId == suite)
                .OrderBy(p => p.Value.Id).Take(19));
        var indexes = new List<SemanticIndexDocument>(); var missing = new List<Guid>();
        foreach (var p in projects)
        {
            var index = await store.Get<SemanticIndexDocument>("semantic-index", p.Value.Id.ToString(), ct);
            if (index is null || index.Value.ProjectRevision != p.Revision || index.Value.ModelKey != key) missing.Add(p.Value.Id);
            else indexes.Add(index.Value);
        }
        if (indexes.All(x => x.Chunks.Length == 0)) return new([], [.. missing]);
        string cacheKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key + "\n" + query.Trim())));
        var cached = await store.Get<SemanticQueryVector>("semantic-query", id.ToString(), ct);
        double[][] vector;
        if (cached?.Value.Key == cacheKey && cached.Value.At > DateTimeOffset.UtcNow.AddHours(-1))
            vector = [cached.Value.Vector];
        else
        {
            vector = await embeddings.Embed(settings, [query.Trim()], ct); ValidateVectors(vector, 1);
            try { await store.Save("semantic-query", id.ToString(), new SemanticQueryVector(cacheKey, DateTimeOffset.UtcNow, vector[0]), cached?.Revision ?? 0, ct); }
            catch (ConcurrencyException) { }
        }
        ValidateVectors(vector, 1);
        var hits = indexes.SelectMany(x => x.Chunks.Select(c => new SemanticHit(x.ProjectId, c.Path, c.Offset,
            c.Text[..Math.Min(c.Text.Length, 500)], Similarity(vector[0], c.Vector))))
            .Where(x => x.Score >= 0).OrderByDescending(x => x.Score).ThenBy(x => x.Path, StringComparer.Ordinal).Take(20).ToArray();
        return new(hits, [.. missing]);
    }
}
