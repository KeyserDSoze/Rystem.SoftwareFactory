using Factory.Business;
using Factory.Domains;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Factory.Infrastructures;

public sealed class ExternalServiceException(string message) : Exception(message) { }

public sealed class AiRouter(IHttpClientFactory clients, IConfiguration config, IDocumentStore store,
    ILogger<AiRouter> log) : IAiRouter
{
    private static int? Tokens(JsonElement usage, string name) =>
        usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty(name, out var value) &&
        value.TryGetInt32(out var n) && n >= 0 ? n : null;

    private async Task Record(AiUsage usage)
    {
        try { await store.Save("ai-usage", usage.Id.ToString(), usage, 0, CancellationToken.None); }
        catch (Exception ex) { log.LogWarning("AI usage could not be saved ({Type})", ex.GetType().Name); }
    }

    public async Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
    {
        if (!settings.Routes.TryGetValue(task, out var targets) || targets.Length == 0)
            throw new DomainException($"Configure an AI route for {task} first.");
        var allowed = config.GetSection("Ai:AllowedHosts").Get<string[]>() ?? ["api.openai.com"];
        var estimate = Math.Max(1, (instruction.Length + input.Length + 3) / 4);
        foreach (var target in targets)
        {
            var integration = settings.Integrations.First(i => i.Id == target.IntegrationId);
            for (var attempt = 0; attempt <= integration.MaxRetries; attempt++)
            {
                var started = Environment.TickCount64;
                string status = "configuration";
                int? inputTokens = null, outputTokens = null;
                double? cost = null;
                bool retry = false;
                var delay = TimeSpan.FromMilliseconds(250 * (1 << attempt));
                try
                {
                    if (integration.MaxInputTokens is int max && estimate > max) { status = "context-limit"; break; }
                    var root = integration.BaseUrl.TrimEnd('/');
                    var uri = integration.Provider == "azure-openai"
                        ? new Uri(root + "/openai/deployments/" + Uri.EscapeDataString(integration.Model) +
                            "/chat/completions?api-version=" + Uri.EscapeDataString(integration.ApiVersion!))
                        : new Uri(root + "/chat/completions");
                    var secret = config[$"Ai:Secrets:{integration.SecretId}"];
                    if (uri.Scheme != "https" || !allowed.Contains(uri.Host, StringComparer.OrdinalIgnoreCase) || string.IsNullOrEmpty(secret))
                        break;
                    using var request = new HttpRequestMessage(HttpMethod.Post, uri);
                    if (integration.Provider == "azure-openai") request.Headers.Add("api-key", secret);
                    else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
                    var body = new Dictionary<string, object>
                    {
                        ["model"] = integration.Model,
                        ["messages"] = new[] { new { role = "system", content = instruction }, new { role = "user", content = input } }
                    };
                    if (integration.MaxOutputTokens is int limit) body["max_tokens"] = limit;
                    request.Content = JsonContent.Create(body);
                    using var response = await clients.CreateClient("ai").SendAsync(request, ct);
                    if (!response.IsSuccessStatusCode)
                    {
                        status = "http-" + (int)response.StatusCode;
                        retry = (int)response.StatusCode is 408 or 429 or >= 500;
                        if (response.Headers.RetryAfter?.Delta is TimeSpan wait && wait > TimeSpan.Zero)
                            delay = TimeSpan.FromSeconds(Math.Min(wait.TotalSeconds, 10));
                    }
                    else
                    {
                        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                        if (json.RootElement.TryGetProperty("usage", out var usage))
                        {
                            inputTokens = Tokens(usage, "prompt_tokens"); outputTokens = Tokens(usage, "completion_tokens");
                            if (inputTokens.HasValue && outputTokens.HasValue &&
                                integration.InputPricePerMillion is double ip && integration.OutputPricePerMillion is double op)
                                cost = (inputTokens.Value * ip + outputTokens.Value * op) / 1_000_000;
                        }
                        var content = json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                        if (!string.IsNullOrWhiteSpace(content)) { status = "succeeded"; return content; }
                        status = "invalid-response";
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
                { status = "provider-error"; retry = true; }
                catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException or FormatException)
                { status = "invalid-response"; }
                finally
                {
                    await Record(new(Guid.NewGuid(), task, integration.Id, integration.Model, status, DateTimeOffset.UtcNow,
                        Environment.TickCount64 - started, estimate, inputTokens, outputTokens, cost));
                }
                if (!retry || attempt == integration.MaxRetries) break;
                await Task.Delay(delay, ct);
            }
        }
        throw new ExternalServiceException($"No configured AI target completed {task}. Check the host allowlist, secrets and provider availability.");
    }
}
