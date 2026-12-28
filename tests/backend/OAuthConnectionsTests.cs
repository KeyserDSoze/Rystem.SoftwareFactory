using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class OAuthConnectionsTests
{
    private sealed class Handler : HttpMessageHandler
    {
        public int Exchanges, Refreshes;
        public List<string> Bodies { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = await request.Content!.ReadAsStringAsync(ct);
            lock (Bodies) Bodies.Add(body);
            bool refresh = body.Contains("grant_type=refresh_token", StringComparison.Ordinal);
            if (refresh) { Interlocked.Increment(ref Refreshes); await Task.Delay(50, ct); }
            else Interlocked.Increment(ref Exchanges);
            return new(HttpStatusCode.OK) { Content = new StringContent(refresh
                ? """{"access_token":"rotated-access","refresh_token":"rotated-refresh","expires_in":3600,"token_type":"Bearer"}"""
                : """{"access_token":"first-access","refresh_token":"first-refresh","expires_in":1,"token_type":"Bearer"}""",
                Encoding.UTF8, "application/json") };
        }
    }
    private sealed class Clients(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }
    private static OAuthConnections Create(MemoryDocumentStore store, Handler handler)
    {
        var values = new Dictionary<string, string?> { ["OAuth:EncryptionKey"] = Convert.ToBase64String(new byte[32]) };
        foreach (var p in new[] { "github", "google", "onedrive" })
        {
            values[$"OAuth:{p}:ClientId"] = "client";
            values[$"OAuth:{p}:ClientSecret"] = "client-secret";
            values[$"OAuth:{p}:RedirectUri"] = $"https://factory.example/api/oauth/{p}/callback";
        }
        return new(store, new Clients(handler), new ConfigurationBuilder().AddInMemoryCollection(values).Build());
    }
    private static string State(string url) => new Uri(url).Query.TrimStart('?').Split('&')
        .Select(x => x.Split('=', 2)).Where(x => x[0] == "state").Select(x => WebUtility.UrlDecode(x[1])).Single();

    [Theory]
    [InlineData("github")]
    [InlineData("google")]
    [InlineData("onedrive")]
    public async Task ConsentIsSingleUseTokensAreEncryptedAndRefreshIsSerialized(string provider)
    {
        var store = new MemoryDocumentStore(); var handler = new Handler(); var oauth = Create(store, handler);
        var auth = await oauth.Begin(provider, default);
        Assert.Equal(provider != "google", auth.Url.Contains("code_challenge="));
        await oauth.Complete(provider, State(auth.Url), "code", false, default);
        await Assert.ThrowsAsync<DomainException>(() => oauth.Complete(provider, State(auth.Url), "code", false, default));
        var stored = (await store.Get<JsonElement>("oauth-connection", provider, default))!.Value;
        Assert.DoesNotContain("first-access", stored.GetRawText());
        Assert.DoesNotContain("first-refresh", stored.GetRawText());
        var tokens = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => oauth.AccessToken(provider, default)));
        Assert.All(tokens, token => Assert.Equal("rotated-access", token));
        Assert.Equal(1, handler.Exchanges); Assert.Equal(1, handler.Refreshes);
        Assert.Contains("first-refresh", handler.Bodies.Last());
        await oauth.Disconnect(provider, default);
        Assert.Null(await oauth.AccessToken(provider, default));
    }

    [Fact]
    public async Task DisconnectInvalidatesPendingConsent()
    {
        var store = new MemoryDocumentStore(); var handler = new Handler(); var oauth = Create(store, handler);
        var auth = await oauth.Begin("google", default);
        await oauth.Disconnect("google", default);
        await Assert.ThrowsAsync<DomainException>(() => oauth.Complete("google", State(auth.Url), "code", false, default));
        Assert.Null(await oauth.AccessToken("google", default));
        Assert.Equal(0, handler.Exchanges);
    }

    [Fact]
    public async Task InvalidStateDoesNotExchangeOrConsumeValidState()
    {
        var store = new MemoryDocumentStore(); var handler = new Handler(); var oauth = Create(store, handler);
        var auth = await oauth.Begin("onedrive", default);
        await Assert.ThrowsAsync<DomainException>(() => oauth.Complete("onedrive", new string('x', 43), "code", false, default));
        Assert.Equal(0, handler.Exchanges);
        await oauth.Complete("onedrive", State(auth.Url), "code", false, default);
        Assert.Equal(1, handler.Exchanges);
    }
}
