using Factory.Business;
using Factory.Domains;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Factory.Infrastructures;

public sealed class ExternalServiceException(string message) : Exception(message) { }

public sealed class AiRouter(IHttpClientFactory clients, IConfiguration config, IDocumentStore store,
    ILogger<AiRouter> log) : IAiRouter, IToolAiRouter
{
    private static int? Tokens(JsonElement usage, string name) =>
        usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty(name, out var value) &&
        value.TryGetInt32(out var n) && n >= 0 ? n : null;

    private async Task Record(AiUsage usage)
    {
        try { await store.Save("ai-usage", usage.Id.ToString(), usage, 0, CancellationToken.None); }
        catch (Exception ex) { log.LogWarning("AI usage could not be saved ({Type})", ex.GetType().Name); }
    }

    private static object Message(AiChatMessage message)
    {
        var result = new Dictionary<string, object?> { ["role"] = message.Role, ["content"] = message.Content };
        if (message.ToolCallId is not null) result["tool_call_id"] = message.ToolCallId;
        if (message.ToolCalls is { Length: > 0 })
            result["tool_calls"] = message.ToolCalls.Select(c => new { id = c.Id, type = "function",
                function = new { name = c.Name, arguments = c.Arguments } });
        return result;
    }

    public async Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
    {
        var result = await Execute(settings, task, [new("system", instruction), new("user", input)], null, ct);
        return result.Content ?? throw new ExternalServiceException("The AI returned no text.");
    }

    public Task<AiToolReply> CompleteWithTools(FactorySettings settings, string task, AiChatMessage[] messages,
        AiToolDefinition[] tools, CancellationToken ct) => Execute(settings, task, messages, tools, ct);

    private async Task<AiToolReply> Execute(FactorySettings settings, string task, AiChatMessage[] messages,
        AiToolDefinition[]? tools, CancellationToken ct)
    {
        if (!settings.Routes.TryGetValue(task, out var targets) || targets.Length == 0)
            throw new DomainException($"Configure an AI route for {task} first.");
        var allowed = config.GetSection("Ai:AllowedHosts").Get<string[]>() ?? ["api.openai.com"];
        var estimate = Math.Max(1, (JsonSerializer.Serialize(messages).Length +
            (tools is null ? 0 : JsonSerializer.Serialize(tools).Length) + 3) / 4);
        foreach (var target in targets)
        {
            var integration = settings.Integrations.First(i => i.Id == target.IntegrationId);
            if (tools is not null && !integration.NativeTools) continue;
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
                    var body = new Dictionary<string, object> { ["model"] = integration.Model, ["messages"] = messages.Select(Message) };
                    if (tools is not null)
                        body["tools"] = tools.Select(t => new { type = "function", function = new {
                            name = t.Name, description = t.Description, parameters = t.Parameters } });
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
                        var message = json.RootElement.GetProperty("choices")[0].GetProperty("message");
                        var content = message.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
                        var calls = new List<AiToolCall>();
                        if (tools is not null && message.TryGetProperty("tool_calls", out var tc) && tc.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var call in tc.EnumerateArray())
                            {
                                var function = call.GetProperty("function");
                                var id = call.GetProperty("id").GetString();
                                var name = function.GetProperty("name").GetString();
                                var args = function.GetProperty("arguments").GetString();
                                if (calls.Count >= 8 || string.IsNullOrEmpty(id) || id.Length > 200 ||
                                    string.IsNullOrEmpty(name) || !Regex.IsMatch(name, "^[a-zA-Z0-9_-]{1,64}$") ||
                                    args is null || args.Length > 180000 || calls.Any(x => x.Id == id))
                                    throw new JsonException();
                                calls.Add(new(id, name, args));
                            }
                        }
                        if (!string.IsNullOrWhiteSpace(content) || calls.Count > 0)
                        { status = "succeeded"; return new(content, [.. calls]); }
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
        throw new ExternalServiceException($"No configured AI target completed {task}. Check the host allowlist, secrets and provider capabilities.");
    }
}
