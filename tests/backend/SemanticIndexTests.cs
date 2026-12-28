using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class SemanticIndexTests
{
    private sealed class Embeddings : IEmbeddingRouter
    {
        public int Calls;
        public Task<double[][]> Embed(FactorySettings settings, string[] texts, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(texts.Select(t => t.Contains("stock", StringComparison.OrdinalIgnoreCase)
                ? new double[] { 1, 0 } : new double[] { 0, 1 }).ToArray());
        }
    }

    private static async Task<(FactoryService Factory, SemanticIndex Index, Embeddings Embeddings)> Setup()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var settings = await factory.Settings(default);
        await factory.SaveSettings(settings.Value with
        {
            Integrations = [new("embed", "https://api.example.com", "chat", "key", EmbeddingModel: "embedding")],
            EmbeddingIntegrationId = "embed", UseSemanticContext = true
        }, settings.Revision, default);
        var embeddings = new Embeddings();
        return (factory, new(store, factory, embeddings), embeddings);
    }

    [Fact]
    public async Task IndexFiltersFilesTracksRevisionsAndCachesQueries()
    {
        var (factory, index, embeddings) = await Setup();
        var p = await factory.Create("App", "Brief", null, ["dotnet"], default);
        p = await factory.Change(p.Value.Id, p.Revision, x => x with { Artifacts = [
            new("src/Stock.cs", "stock inventory"), new("src/appsettings.json", "secret"),
            new("src/.env", "secret"), new("docs/guide.md", "usage")] }, default);
        var status = await index.Build(p.Value.Id, p.Revision, default);
        Assert.True(status.Fresh); Assert.Equal(2, status.Chunks);
        var hits = await index.Search(p.Value.Id, "stock", false, default);
        Assert.Equal("src/Stock.cs", hits.Hits[0].Path);
        Assert.DoesNotContain(hits.Hits, h => h.Path.Contains("settings"));
        await index.Search(p.Value.Id, "stock", false, default);
        Assert.Equal(2, embeddings.Calls);
        p = await factory.Change(p.Value.Id, p.Revision, x => x with { Brief = "Changed" }, default);
        Assert.False((await index.Status(p.Value.Id, default)).Fresh);
        Assert.Contains(p.Value.Id, (await index.Search(p.Value.Id, "stock", false, default)).MissingOrStale);
        await Assert.ThrowsAsync<ConcurrencyException>(() => index.Build(p.Value.Id, p.Revision - 1, default));
    }

    [Fact]
    public async Task SuiteSearchNeverIncludesUnrelatedProjects()
    {
        var (factory, index, _) = await Setup();
        var suite = await factory.CreateSuite("Suite", default);
        async Task<Stored<SoftwareProject>> Add(Guid? suiteId)
        {
            var p = await factory.Create("App", "Brief", suiteId, ["dotnet"], default);
            p = await factory.Change(p.Value.Id, p.Revision, x => x with { Artifacts = [new("src/Stock.cs", "stock")] }, default);
            await index.Build(p.Value.Id, p.Revision, default); return p;
        }
        var a = await Add(suite.Id); var b = await Add(suite.Id); var other = await Add(null);
        var result = await index.Search(a.Value.Id, "stock", true, default);
        Assert.Contains(result.Hits, h => h.ProjectId == b.Value.Id);
        Assert.DoesNotContain(result.Hits, h => h.ProjectId == other.Value.Id);
        Assert.Single((await index.Search(a.Value.Id, "stock", false, default)).Hits);
    }
}
