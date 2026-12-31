using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class SpecialistResearchTests
{
    private sealed class Ai(params string[] replies) : IAiRouter
    {
        public List<string> Inputs { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Inputs.Add(input);
            return Task.FromResult(replies[Inputs.Count - 1]);
        }
    }
    private sealed class Replicas : ISettingsReplica
    {
        public Task Export(string p, string t, FactorySettings s, CancellationToken ct) => throw new NotSupportedException();
        public Task<FactorySettings> Import(string p, string t, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class FakeSearch : IResearchSearch
    {
        public string? Query;
        public Task<ResearchSource[]> Search(string query, CancellationToken ct)
        {
            Query = query;
            return Task.FromResult(new[] { new ResearchSource("https://example.com/spec", "Stock uses integer units.") });
        }
    }
    private sealed class FakePage : IResearchPageReader
    {
        public Task<ResearchSource> Read(string url, CancellationToken ct) =>
            Task.FromResult(new ResearchSource(url, "Stock uses integer units. Specification."));
    }
    private sealed class Handler : HttpMessageHandler
    {
        public string? Body;
        public string? Token;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://api.search.brave.com/res/v1/web/search", request.RequestUri!.AbsoluteUri);
            Body = await request.Content!.ReadAsStringAsync(ct);
            Token = request.Headers.GetValues("X-Subscription-Token").Single();
            return new(HttpStatusCode.OK) { Content = new StringContent("""
                {"web":{"results":[{"url":"https://example.com/spec","description":"<b>Stock</b> units &amp; totals"},
                {"url":"http://localhost/private","description":"private"},{"url":"https://example.com/spec","description":"duplicate"}]}}
                """, Encoding.UTF8, "application/json") };
        }
    }
    private sealed class Clients(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    [Fact]
    public async Task DiscoveryUsesOnlyTheExplicitQueryAndFiltersResults()
    {
        var handler = new Handler();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Research:BraveToken"] = "test-token" }).Build();
        var search = new BraveResearchSearch(new Clients(handler), config);
        var results = await search.Search("stock units", default);
        Assert.Equal("Stock units & totals", Assert.Single(results).Evidence);
        Assert.Equal("test-token", handler.Token);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("stock units", body.RootElement.GetProperty("q").GetString());
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var project = await factory.Create("Stock", "Private brief", null, ["dotnet"], default);
        var fake = new FakeSearch(); var workspace = new ResearchWorkspace(store, factory, null!, fake);
        await workspace.Discover(project.Value.Id, "public query", default);
        Assert.Equal("public query", fake.Query);
        await Assert.ThrowsAsync<DomainException>(() => workspace.Discover(project.Value.Id, new string('a', 201), default));
    }

    [Fact]
    public async Task SpecialistsAndDirectorResearchAreCheckpointedAndRequireApproval()
    {
        const string design = """
          {"features":[{"id":"stock","name":"Stock","description":"Track stock","children":[],
          "acceptanceCriteria":["Listed"],"flows":[{"id":"list","description":"List","featureIds":["stock"],
          "steps":["Open"],"expected":"Listed"}]}]}
          """;
        const string review = """{"findings":[]}""";
        const string request = """{"verdict":"revise","score":5,"reason":"Need evidence","actions":[],"research":{"query":"stock units specification","reason":"Confirm units"}}""";
        const string approve = """{"verdict":"approve","score":9,"reason":"Evidence reviewed","actions":[]}""";
        var store = new MemoryDocumentStore();
        var ai = new Ai("brainstorm", "specialist guidance", design, review, review, request, approve);
        var factory = new FactoryService(store, ai, new Replicas());
        var settings = FactorySettings.Default() with {
            ProjectTeamProfiles = [new("design", "functional-analyst", ["reviewer", "functional-analyst"], "reviewer",
                ConsultantRoleIds: ["test-engineer"], MaxResearchRequests: 1)] };
        await factory.SaveSettings(settings, 0, default);
        var workspace = new ResearchWorkspace(store, factory, ai, new FakeSearch(), new FakePage());
        var engine = new ProjectWorkflow(store, factory, ai, workspace);
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        var run = await engine.Start(project.Value.Id, project.Revision, "design", null, default);
        while (run.Value.Phase is "brainstorm" or "consult" or "create" or "review" or "decide")
            run = await engine.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("awaiting-research", run.Value.Phase);
        Assert.Equal("test-engineer", Assert.Single(run.Value.Consultations!).RoleId);
        Assert.Contains("specialist guidance", ai.Inputs[2]);
        await Assert.ThrowsAsync<DomainException>(() => engine.Step(run.Value.Id, run.Revision, default));
        await Assert.ThrowsAsync<DomainException>(() => engine.ResolveResearch(run.Value.Id, run.Revision, true,
            "Finding", [new("http://example.com", "Evidence")], "Reviewed", default));
        await Assert.ThrowsAsync<DomainException>(() => engine.ResolveResearch(run.Value.Id, run.Revision, true,
            "Finding", [new("https://example.com/spec", "Unmatched claim")], "Reviewed", default, true));
        Assert.Empty(await workspace.List(project.Value.Id, default));
        run = await engine.ResolveResearch(run.Value.Id, run.Revision, true, "Stock uses integer units.",
            [new("https://example.com/spec", "Stock uses integer units.")], "Reviewed source", default, true);
        Assert.Equal("decide", run.Value.Phase);
        Assert.Equal("approved", Assert.Single(run.Value.Research!).Outcome);
        run = await engine.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("awaiting-approval", run.Value.Phase);
        Assert.Contains("Stock uses integer units.", ai.Inputs[^1]);
        var note = Assert.Single(await workspace.List(project.Value.Id, default), n => n.Value.Status == "approved");
        Assert.Equal("matched", Assert.Single(note.Value.SourceChecks!).Result);
    }

    [Fact]
    public void InvalidConsultantsAndResearchBudgetsAreRejected()
    {
        var settings = FactorySettings.Default();
        Assert.Throws<DomainException>(() => (settings with { ProjectTeamProfiles = [
            new("design", "brainstormer", ["reviewer"], "reviewer", ConsultantRoleIds: ["missing"])] }).Validate());
        Assert.Throws<DomainException>(() => (settings with { ProjectTeamProfiles = [
            new("design", "brainstormer", ["reviewer"], "reviewer", MaxResearchRequests: 4)] }).Validate());
    }
}
