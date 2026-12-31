using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using Xunit;

namespace Factory.Tests;

public sealed class ModelTokenCounterTests
{
    private static AiIntegration Integration(string model, string provider = "openai-compatible") =>
        new("id", "https://api.example.com", model, "secret", provider);

    [Fact]
    public void KnownModelsUseLocalVocabulariesAndUnknownModelsUseFallback()
    {
        Assert.Equal("o200k_base", ModelTokenCounter.Resolve(Integration("gpt-4o-mini"), false));
        Assert.Equal("o200k_base", ModelTokenCounter.Resolve(Integration("gpt-5"), false));
        Assert.Equal("o200k_base", ModelTokenCounter.Resolve(Integration("gpt-5.4-mini"), false));
        Assert.Equal("cl100k_base", ModelTokenCounter.Resolve(Integration("gpt-4-0613"), false));
        Assert.Equal("cl100k_base", ModelTokenCounter.Resolve(Integration("text-embedding-3-small") with { EmbeddingModel = "text-embedding-3-small" }, true));
        Assert.Equal("characters", ModelTokenCounter.Resolve(Integration("custom"), false));
        Assert.Equal("characters", ModelTokenCounter.Resolve(Integration("gpt-4o", "azure-openai"), false));
        Assert.Equal("o200k_base", ModelTokenCounter.Resolve(Integration("deployment", "azure-openai") with { TokenizerEncoding = "o200k_base" }, false));
        Assert.Equal("cl100k_base", ModelTokenCounter.Resolve(Integration("deployment", "azure-openai") with { EmbeddingTokenizerEncoding = "cl100k_base" }, true));
    }

    [Fact]
    public void CountsContentAndChatFramingWithoutNetwork()
    {
        Assert.Equal(16, ModelTokenCounter.CountText("Text tokenization is the process of splitting a string into a list of tokens.", "o200k_base"));
        Assert.Equal(2, ModelTokenCounter.CountText("hello world", "cl100k_base"));
        Assert.True(ModelTokenCounter.CountText("Example <|endoftext|> 日本語", "o200k_base") > 1);
        var model = Integration("gpt-4o");
        var plain = ModelTokenCounter.Chat(model, [new("user", "hello world")], null);
        var tools = ModelTokenCounter.Chat(model, [new("user", "hello world")], [
            new("read", "Read a file", System.Text.Json.JsonDocument.Parse("""{"type":"object"}""").RootElement.Clone())]);
        Assert.Equal("o200k_base", plain.Method);
        Assert.True(plain.Tokens > 2);
        Assert.True(tools.Tokens > plain.Tokens);
    }

    [Fact]
    public void ValidationRejectsUnknownEncodingAndCalibrationSeparatesMethods()
    {
        var settings = FactorySettings.Default() with { Integrations = [Integration("model") with { TokenizerEncoding = "bad" }] };
        Assert.Throws<DomainException>(() => settings.Validate());
        AiUsage Sample(string? method) => new(Guid.NewGuid(), "analysis", "id", "model", "succeeded",
            DateTimeOffset.UtcNow, 1, 100, 200, 1, null, EstimateMethod: method);
        var history = new[] { Sample(null), Sample("characters"), Sample("characters") };
        Assert.Equal(200, AiTokenEstimate.Calibrate(100, history, "id", "model", "characters"));
        Assert.Equal(100, AiTokenEstimate.Calibrate(100, history, "id", "model", "o200k_base"));
    }

    private sealed class Handler : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent("""{"choices":[{"message":{"content":"done"}}],"usage":{"prompt_tokens":12,"completion_tokens":1}}""")
            });
        }
    }
    private sealed class Clients(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    [Fact]
    public async Task RouterUsesTheSelectedMethodForLimitsAndRecordsIt()
    {
        var store = new MemoryDocumentStore(); var handler = new Handler();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Ai:AllowedHosts:0"] = "api.example.com", ["Ai:Secrets:secret"] = "key"
        }).Build();
        var router = new AiRouter(new Clients(handler), config, store, NullLogger<AiRouter>.Instance);
        var integration = Integration("gpt-4o");
        var estimate = ModelTokenCounter.Chat(integration, [new("system", "instruction"), new("user", "hello world")], null);
        var settings = FactorySettings.Default() with {
            Integrations = [integration with { MaxInputTokens = estimate.Tokens }],
            Routes = new() { ["analysis"] = [new("id")] }
        };
        Assert.Equal("done", await router.Complete(settings, "analysis", "instruction", "hello world", default));
        settings = settings with { Integrations = [integration with { MaxInputTokens = estimate.Tokens - 1 }] };
        await Assert.ThrowsAsync<ExternalServiceException>(() => router.Complete(settings, "analysis", "instruction", "hello world", default));
        Assert.Equal(1, handler.Calls);
        var usage = (await store.List<AiUsage>("ai-usage", default)).Select(x => x.Value).ToArray();
        Assert.All(usage, u => Assert.Equal("o200k_base", u.EstimateMethod));
        Assert.Contains(usage, u => u.Status == "context-limit");
    }
}
