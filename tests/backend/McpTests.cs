using Factory.Business;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class McpTests
{
    [Fact]
    public async Task InitializeAndNotificationsUseStatelessProtocol()
    {
        var gateway = new McpGateway(null!);
        var result = await gateway.Handle(JsonDocument.Parse("""{"jsonrpc":"2.0","id":1,"method":"initialize"}""").RootElement, default);
        Assert.Equal(200, result.Status);
        Assert.Contains("2025-03-26", JsonSerializer.Serialize(result.Body));
        var notification = await gateway.Handle(JsonDocument.Parse("""{"jsonrpc":"2.0","method":"notifications/initialized"}""").RootElement, default);
        Assert.Equal(202, notification.Status);
        Assert.Null(notification.Body);
    }

    [Fact]
    public async Task UnknownMethodsAndInvalidArgumentsAreRejected()
    {
        var gateway = new McpGateway(null!);
        foreach (var input in new[] {
            """{"jsonrpc":"2.0","id":1,"method":"unknown"}""",
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"read_artifact","arguments":{"projectId":"bad"}}}"""
        })
        {
            var result = await gateway.Handle(JsonDocument.Parse(input).RootElement, default);
            Assert.Contains("error", JsonSerializer.Serialize(result.Body));
        }
    }
}
