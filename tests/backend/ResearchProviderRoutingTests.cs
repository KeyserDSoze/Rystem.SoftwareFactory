using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class ResearchProviderRoutingTests
{
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request, ct);
    }
    private sealed class Clients(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }
    private static IConfiguration Config(string? order = "brave,tavily") =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Research:SearchProviders"] = order, ["Research:BraveToken"] = "brave-key", ["Research:TavilyToken"] = "tavily-key"
        }).Build();
    private static ResearchSearchRouter Router(IConfiguration config, Handler handler) =>
        new(config, [new BraveResearchSearch(new Clients(handler), config), new TavilyResearchSearch(new Clients(handler), config)]);
    private static HttpResponseMessage Reply(HttpStatusCode status, string body = "{}") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task TransientFailureFallsBackInConfiguredOrderWithAttribution()
    {
        var hosts = new List<string>();
        var handler = new Handler(async (r, ct) => {
            hosts.Add(r.RequestUri!.Host);
            if (r.RequestUri.Host == "api.search.brave.com") return Reply(HttpStatusCode.TooManyRequests);
            Assert.Equal(HttpMethod.Post, r.Method);
            Assert.Equal("Bearer", r.Headers.Authorization!.Scheme);
            Assert.Equal("tavily-key", r.Headers.Authorization.Parameter);
            using var json = JsonDocument.Parse(await r.Content!.ReadAsStringAsync(ct));
            Assert.Equal("stock units", json.RootElement.GetProperty("query").GetString());
            Assert.False(json.RootElement.GetProperty("include_answer").GetBoolean());
            Assert.False(json.RootElement.GetProperty("include_raw_content").GetBoolean());
            return Reply(HttpStatusCode.OK, """{"results":[{"url":"https://example.com/spec","content":"<b>Stock</b> units"},{"url":"https://127.0.0.1/private","content":"private"}]}""");
        });
        var router = Router(Config(), handler);
        Assert.Equal(["brave", "tavily"], router.Providers());
        var source = Assert.Single(await router.Search("stock units", default));
        Assert.Equal("tavily", source.Provider); Assert.Equal("Stock units", source.Evidence);
        Assert.Equal(["api.search.brave.com", "api.tavily.com"], hosts);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.OK)]
    public async Task DoesNotSendToAnotherProviderForBadQueriesOrEmptyResults(HttpStatusCode status)
    {
        int calls = 0;
        var router = Router(Config(), new Handler((_, _) => {
            calls++; return Task.FromResult(Reply(status, """{"web":{"results":[]}}"""));
        }));
        if (status == HttpStatusCode.OK) Assert.Empty(await router.Search("query", default));
        else await Assert.ThrowsAsync<HttpRequestException>(() => router.Search("query", default));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task DefaultDoesNotSendToTavilyAndCancellationStopsFallback()
    {
        int calls = 0;
        var handler = new Handler((_, _) => { calls++; return Task.FromResult(Reply(HttpStatusCode.ServiceUnavailable)); });
        var router = Router(Config(null), handler);
        Assert.Equal(["brave"], router.Providers());
        await Assert.ThrowsAsync<HttpRequestException>(() => router.Search("query", default));
        Assert.Equal(1, calls);
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Router(Config(), handler).Search("query", cancel.Token));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task MalformedProviderResponseCanFallBackAndUnknownConfigurationIsRejected()
    {
        int calls = 0;
        var router = Router(Config(), new Handler((r, _) => {
            calls++; return Task.FromResult(r.RequestUri!.Host == "api.search.brave.com"
                ? Reply(HttpStatusCode.OK, "not json") : Reply(HttpStatusCode.OK, """{"results":[]}"""));
        }));
        Assert.Empty(await router.Search("query", default)); Assert.Equal(2, calls);
        Assert.Throws<DomainException>(() => Router(Config("brave,unknown"), new Handler((_, _) => throw new Exception())).Providers());
    }

    [Fact]
    public async Task ProviderOrderMustMatchTheReviewedConfigurationBeforeAnyRequest()
    {
        int calls = 0;
        var router = Router(Config(), new Handler((_, _) => { calls++; return Task.FromResult(Reply(HttpStatusCode.OK)); }));
        await Assert.ThrowsAsync<DomainException>(() => router.SearchAuthorized("query", ["brave"], default));
        await Assert.ThrowsAsync<DomainException>(() => router.SearchAuthorized("query", ["tavily", "brave"], default));
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task CancellationBetweenProvidersDoesNotSendTheQueryAgain()
    {
        using var cancel = new CancellationTokenSource();
        int calls = 0;
        var router = Router(Config(), new Handler((_, _) => {
            calls++; cancel.Cancel(); return Task.FromResult(Reply(HttpStatusCode.TooManyRequests));
        }));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => router.SearchAuthorized("query", ["brave", "tavily"], cancel.Token));
        Assert.Equal(1, calls);
    }
}
