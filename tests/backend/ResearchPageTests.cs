using Factory.Domains;
using Factory.Business;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using System.Net;
using Xunit;

namespace Factory.Tests;

public sealed class ResearchPageTests
{
    [Theory]
    [InlineData("127.0.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("10.0.0.1", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("192.0.2.1", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("::1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("2002:7f00:1::", false)]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700:4700::1111", true)]
    public void PublicAddressesOnly(string address, bool expected) =>
        Assert.Equal(expected, ResearchPagePolicy.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("http://docs.example.com/page")]
    [InlineData("https://docs.example.com.evil.test/page")]
    [InlineData("https://docs.example.com@evil.test/page")]
    [InlineData("https://docs.example.com:8443/page")]
    [InlineData("https://127.0.0.1/page")]
    [InlineData("https://docs.example.com/page#fragment")]
    [InlineData("https://docs.example.com\\@evil.test/page")]
    public void RejectsUnapprovedUrls(string url)
    {
        var policy = new ResearchPagePolicy(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Research:AllowedHosts"] = "docs.example.com" }).Build());
        Assert.Throws<DomainException>(() => policy.Validate(url));
    }

    [Fact]
    public void AllowsExactConfiguredHost()
    {
        var policy = new ResearchPagePolicy(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Research:AllowedHosts"] = "docs.example.com" }).Build());
        Assert.Equal("docs.example.com", policy.Validate("https://docs.example.com/page").Host);
        Assert.Throws<DomainException>(() => policy.Validate("https://sub.docs.example.com/page"));
    }

    [Fact]
    public void MixedDnsAnswersAreRejected()
    {
        Assert.Throws<HttpRequestException>(() => ResearchPagePolicy.ValidateAddresses(
            [IPAddress.Parse("8.8.8.8"), IPAddress.Loopback]));
        Assert.Throws<HttpRequestException>(() => ResearchPagePolicy.ValidateAddresses([]));
        Assert.Single(ResearchPagePolicy.ValidateAddresses([IPAddress.Parse("8.8.8.8")]));
    }

    [Fact]
    public void TransportDisablesRedirectsAndProxies()
    {
        using var handler = ResearchPageTransport.Create(Policy());
        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseProxy);
        Assert.False(handler.UseCookies);
        Assert.NotNull(handler.ConnectCallback);
    }

    private sealed class NonSeekable(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(respond(request));
    }
    private sealed class Clients(Func<HttpRequestMessage, HttpResponseMessage> respond) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler(respond));
    }
    private static ResearchPagePolicy Policy() => new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["Research:AllowedHosts"] = "docs.example.com" }).Build());

    [Fact]
    public async Task ReadsBoundedTextWithoutScriptsOrSubresources()
    {
        int calls = 0;
        var clients = new Clients(request =>
        {
            calls++;
            Assert.True(request.Options.TryGetValue(ResearchPageTransport.PrivateRequest, out var marked) && marked);
            Assert.Equal(HttpVersion.Version11, request.Version);
            Assert.Equal(HttpVersionPolicy.RequestVersionExact, request.VersionPolicy);
            return new(HttpStatusCode.OK) { Content = new StringContent(
                "<html><head><title>Hidden</title></head><body><p>Stock &amp; units</p><script>secret()</script><style>hidden</style><img src='https://other.example/x'>Available</body></html>",
                System.Text.Encoding.UTF8, "text/html") };
        });
        var result = await new ResearchPageReader(clients, Policy()).Read("https://docs.example.com/page", default);
        Assert.Equal("Stock & units Available", result.Evidence);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task RejectsRedirectsBinaryAndOversizedResponses()
    {
        foreach (var response in new[]
        {
            new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://other.example/") } },
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("data", System.Text.Encoding.UTF8, "application/json") },
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('x', 256001), System.Text.Encoding.UTF8, "text/plain") }
        })
        {
            var reader = new ResearchPageReader(new Clients(_ => response), Policy());
            await Assert.ThrowsAsync<HttpRequestException>(() => reader.Read("https://docs.example.com/page", default));
        }
    }

    [Fact]
    public async Task LimitsTextAndDoesNotRequestDisallowedHosts()
    {
        int calls = 0;
        var reader = new ResearchPageReader(new Clients(_ =>
        {
            calls++;
            return new(HttpStatusCode.OK) { Content = new StringContent(new string('a', 5000), System.Text.Encoding.UTF8, "text/plain") };
        }), Policy());
        await Assert.ThrowsAsync<DomainException>(() => reader.Read("https://other.example/page", default));
        Assert.Equal(0, calls);
        Assert.Equal(4000, (await reader.Read("https://docs.example.com/page", default)).Evidence.Length);
    }

    [Fact]
    public async Task EnforcesByteLimitWithoutContentLength()
    {
        var reader = new ResearchPageReader(new Clients(_ =>
        {
            var content = new StreamContent(new NonSeekable(new byte[256001]));
            content.Headers.ContentType = new("text/plain");
            return new(HttpStatusCode.OK) { Content = content };
        }), Policy());
        await Assert.ThrowsAsync<HttpRequestException>(() => reader.Read("https://docs.example.com/page", default));
    }
}
