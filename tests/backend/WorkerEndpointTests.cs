using Factory.Local;
using Xunit;

namespace Factory.Tests;

public sealed class WorkerEndpointTests
{
    [Theory]
    [InlineData("https://factory.example/api-host", true)]
    [InlineData("http://127.0.0.1:8080", true)]
    [InlineData("http://localhost:8080", true)]
    [InlineData("http://example.org", false)]
    [InlineData("https://user:pass@example.org", false)]
    [InlineData("https://example.org/?token=x", false)]
    public void RemoteWorkerRequiresProtectedEndpoint(string url, bool accepted)
    {
        if (accepted) Assert.NotNull(WorkerEndpoint.Parse(url));
        else Assert.Throws<InvalidOperationException>(() => WorkerEndpoint.Parse(url));
    }

    [Fact]
    public void InsecureHttpRequiresExplicitOptIn()
    {
        Assert.Equal("http", WorkerEndpoint.Parse("http://192.168.1.2:8080", true).Scheme);
        Assert.Throws<InvalidOperationException>(() => WorkerEndpoint.Parse("ftp://example.org", true));
    }
}
