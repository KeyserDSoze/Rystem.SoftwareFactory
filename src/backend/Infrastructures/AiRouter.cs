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
    ILogger<AiRouter> log) : IBudgetAwareAiRouter, IToolAiRouter, IEmbeddingRouter, IStreamingToolAiRouter, IProvenanceAiRouter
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
        return (await CompleteWithProvenance(settings, task, instruction, input, ct)).Text;
    }

    public async Task<AiCompletion> CompleteWithProvenance(FactorySettings settings, string task, string instruction,
        string input, CancellationToken ct)
    {
        var result = await Execute(settings, task, [new("system", instruction), new("user", input)], null, ct);
        return new(result.Reply.Content ?? throw new ExternalServiceException("The AI returned no text."), result.Source);
    }

    public async Task<AiToolReply> CompleteWithTools(FactorySettings settings, string task, AiChatMessage[] messages,
        AiToolDefinition[] tools, CancellationToken ct) => (await Execute(settings, task, messages, tools, ct)).Reply;

    private sealed record ExecutionResult(AiToolReply Reply, AiExecutionSource Source);

    private sealed class StreamAttempt
    {
        public readonly DateTimeOffset At = DateTimeOffset.UtcNow;
        public readonly long Started = Environment.TickCount64;
        public Guid? UsageId;
        public string Status = "configuration";
        public bool Sent, Retryable;
        public int Estimate;
        public string EstimateMethod = "characters";
        public int? InputTokens, OutputTokens;
        public double? Cost;
        public TimeSpan Delay;
    }

    public async IAsyncEnumerable<AiStreamPart> StreamWithTools(FactorySettings settings, string task,
        AiChatMessage[] messages, AiToolDefinition[] tools, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var trace = new AiRouteTraceRecorder(store, log, task, "stream");
        await trace.Start();
        bool visible = false, completed = false;
        try
        {
            if (AiBudgetContext.Current is not null) throw new DomainException("Streaming is unavailable for budgeted work.");
            if (!settings.Routes.TryGetValue(task, out var targets) || targets.Length == 0)
                throw new DomainException($"Configure an AI route for {task} first.");
            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                ct.ThrowIfCancellationRequested();
                var integration = settings.Integrations.FirstOrDefault(i => i.Id == targets[targetIndex].IntegrationId);
                if (integration is null || !integration.NativeTools || !integration.StreamingTools)
                {
                    await trace.Attempt(new(null, targetIndex, 0, integration?.Id ?? targets[targetIndex].IntegrationId,
                        integration?.Model ?? "", integration?.Provider ?? "", "unsupported-stream", false, false, DateTimeOffset.UtcNow, 0));
                    continue;
                }
                for (int index = 0; index <= integration.MaxRetries; index++)
                {
                    ct.ThrowIfCancellationRequested();
                    var attempt = new StreamAttempt { Delay = TimeSpan.FromMilliseconds(250 * (1 << index)) };
                    Exception? error = null;
                    bool retry = false;
                    var iterator = StreamTarget(integration, messages, tools, attempt, trace, targetIndex, index, ct).GetAsyncEnumerator(ct);
                    try
                    {
                        while (true)
                        {
                            bool next;
                            try { next = await iterator.MoveNextAsync(); }
                            catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or ExternalServiceException
                                or DomainException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException)
                            {
                                error = ex;
                                if (ct.IsCancellationRequested) attempt.Status = "cancelled";
                                else if (ex is HttpRequestException or IOException or OperationCanceledException)
                                { attempt.Status = "provider-error"; attempt.Retryable = true; }
                                else if (attempt.Status == "provider-error") attempt.Status = "invalid-response";
                                break;
                            }
                            if (!next) break;
                            var part = iterator.Current;
                            visible = true;
                            if (part.Reply is not null) completed = true;
                            yield return part;
                        }
                    }
                    finally
                    {
                        await iterator.DisposeAsync();
                        if (error is null && attempt.Status != "succeeded")
                            attempt.Status = ct.IsCancellationRequested ? "cancelled" : "incomplete";
                        retry = error is not null && attempt.Retryable && !visible && !ct.IsCancellationRequested && index < integration.MaxRetries;
                        long duration = Environment.TickCount64 - attempt.Started;
                        if (attempt.UsageId is Guid usageId)
                            await Record(new(usageId, task, integration.Id, integration.Model, attempt.Status, attempt.At,
                                duration, attempt.Estimate, attempt.InputTokens, attempt.OutputTokens, attempt.Cost, trace.Id, targetIndex, index, "stream", attempt.EstimateMethod));
                        await trace.Attempt(new(attempt.UsageId, targetIndex, index, integration.Id, integration.Model,
                            integration.Provider, attempt.Status, attempt.Sent, retry, attempt.At, duration));
                    }
                    if (error is null) yield break;
                    // Once output reaches the caller, replaying on another target would duplicate content.
                    if (visible || ct.IsCancellationRequested)
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
                    if (!retry) break;
                    await Task.Delay(attempt.Delay, ct);
                }
            }
            throw new ExternalServiceException($"No streaming AI target completed {task}. Check the configured targets.");
        }
        finally
        {
            await trace.Finish(completed ? "succeeded" : ct.IsCancellationRequested ? "cancelled" : visible ? "incomplete" : "failed");
        }
    }

    private async IAsyncEnumerable<AiStreamPart> StreamTarget(AiIntegration integration,
        AiChatMessage[] messages, AiToolDefinition[] tools, StreamAttempt attempt, AiRouteTraceRecorder trace, int targetIndex, int attemptIndex,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var root = integration.BaseUrl.TrimEnd('/');
        var uri = integration.Provider == "azure-openai"
            ? new Uri(root + "/openai/deployments/" + Uri.EscapeDataString(integration.Model) +
                "/chat/completions?api-version=" + Uri.EscapeDataString(integration.ApiVersion!))
            : new Uri(root + "/chat/completions");
        var allowed = config.GetSection("Ai:AllowedHosts").Get<string[]>() ?? ["api.openai.com"];
        var secret = config[$"Ai:Secrets:{integration.SecretId}"];
        if (uri.Scheme != "https" || !allowed.Contains(uri.Host, StringComparer.OrdinalIgnoreCase) || string.IsNullOrEmpty(secret))
            throw new DomainException("The streaming endpoint or credential is not configured.");
        var estimate = ModelTokenCounter.Chat(integration, messages, tools);
        var history = (await store.List<AiUsage>("ai-usage", ct)).Select(x => x.Value);
        if (integration.MaxInputTokens is int max &&
            AiTokenEstimate.Calibrate(estimate.Tokens, history, integration.Id, integration.Model, estimate.Method) > max)
            throw new DomainException("The streaming context exceeds the configured limit.");
        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        if (integration.Provider == "azure-openai") request.Headers.Add("api-key", secret);
        else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        var body = new Dictionary<string, object> { ["model"] = integration.Model, ["messages"] = messages.Select(Message),
            ["stream"] = true, ["stream_options"] = new { include_usage = true },
            ["tools"] = tools.Select(t => new { type = "function", function = new { name = t.Name, description = t.Description, parameters = t.Parameters } }) };
        if (integration.MaxOutputTokens is int limit) body["max_tokens"] = limit;
        request.Content = JsonContent.Create(body);
        attempt.UsageId = Guid.NewGuid();
        attempt.Estimate = estimate.Tokens;
        attempt.EstimateMethod = estimate.Method;
        attempt.Status = "provider-error";
        var content = new System.Text.StringBuilder();
        var calls = new SortedDictionary<int, (System.Text.StringBuilder Id, System.Text.StringBuilder Name, System.Text.StringBuilder Args)>();
        bool finished = false, done = false;
        await trace.BeginAttempt(new(attempt.UsageId.Value, targetIndex, attemptIndex, integration.Id, integration.Model, integration.Provider, attempt.At));
        attempt.Sent = true;
        using var response = await clients.CreateClient("ai").SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            attempt.Status = "http-" + (int)response.StatusCode;
            attempt.Retryable = (int)response.StatusCode is 408 or 429 or >= 500;
            if (response.Headers.RetryAfter?.Delta is TimeSpan wait && wait > TimeSpan.Zero)
                attempt.Delay = TimeSpan.FromSeconds(Math.Min(wait.TotalSeconds, 10));
            throw new ExternalServiceException("Streaming request failed.");
        }
        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(ct) is string line)
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
            var data = line[5..].Trim();
            if (data == "[DONE]") { done = true; break; }
            if (data.Length > 250000) throw new ExternalServiceException("Streaming event exceeded the size limit.");
            using var json = JsonDocument.Parse(data);
            var value = json.RootElement;
            if (value.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                attempt.InputTokens = Tokens(usage, "prompt_tokens"); attempt.OutputTokens = Tokens(usage, "completion_tokens");
                if (attempt.InputTokens.HasValue && attempt.OutputTokens.HasValue && integration.InputPricePerMillion is double ip && integration.OutputPricePerMillion is double op)
                    attempt.Cost = (attempt.InputTokens.Value * ip + attempt.OutputTokens.Value * op) / 1_000_000;
            }
            if (!value.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0) continue;
            var choice = choices[0];
            if (choice.TryGetProperty("finish_reason", out var finish) && finish.ValueKind == JsonValueKind.String)
            {
                if (finish.GetString() is not ("stop" or "tool_calls" or "function_call")) throw new ExternalServiceException("Streaming response was incomplete.");
                finished = true;
            }
            if (!choice.TryGetProperty("delta", out var delta)) continue;
            if (delta.TryGetProperty("content", out var text) && text.ValueKind == JsonValueKind.String && text.GetString() is string fragment)
            {
                content.Append(fragment);
                if (content.Length > 16000) throw new ExternalServiceException("Streaming response exceeded the size limit.");
                if (fragment.Length > 0) yield return new(fragment);
            }
            if (delta.TryGetProperty("tool_calls", out var toolCalls) && toolCalls.ValueKind == JsonValueKind.Array)
            foreach (var call in toolCalls.EnumerateArray())
            {
                int index = call.GetProperty("index").GetInt32();
                if (index is < 0 or >= 8) throw new ExternalServiceException("Invalid streamed tool index.");
                if (!calls.TryGetValue(index, out var item)) calls[index] = item = (new(), new(), new());
                if (call.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String) item.Id.Append(id.GetString());
                if (call.TryGetProperty("function", out var fn))
                {
                    if (fn.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String) item.Name.Append(name.GetString());
                    if (fn.TryGetProperty("arguments", out var args) && args.ValueKind == JsonValueKind.String) item.Args.Append(args.GetString());
                }
                if (item.Id.Length > 200 || item.Name.Length > 64 || item.Args.Length > 180000)
                    throw new ExternalServiceException("Invalid streamed tool call.");
            }
        }
        if (!done || !finished) throw new ExternalServiceException("Streaming response ended unexpectedly.");
        var result = calls.Values.Select(x => new AiToolCall(x.Id.ToString(), x.Name.ToString(), x.Args.ToString())).ToArray();
        if (result.Any(c => string.IsNullOrEmpty(c.Id) || !Regex.IsMatch(c.Name, "^[a-zA-Z0-9_-]{1,64}$") || string.IsNullOrEmpty(c.Arguments)) ||
            result.Select(c => c.Id).Distinct().Count() != result.Length || (content.Length == 0 && result.Length == 0))
            throw new ExternalServiceException("Invalid streamed response.");
        attempt.Status = "succeeded";
        yield return new(null, new(content.Length == 0 ? null : content.ToString(), result));
    }

    public async Task<double[][]> Embed(FactorySettings settings, string[] texts, CancellationToken ct)
    {
        var trace = new AiRouteTraceRecorder(store, log, "embedding", "embedding");
        await trace.Start();
        string status = "failed";
        try
        {
            ct.ThrowIfCancellationRequested();
            var result = await EmbedCore(settings, texts, trace, ct);
            status = "succeeded";
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { status = "cancelled"; throw; }
        finally
        {
            if (trace.AttemptCount == 0)
            {
                var integration = settings.Integrations.FirstOrDefault(i => i.Id == settings.EmbeddingIntegrationId);
                await trace.Attempt(new(null, 0, 0, integration?.Id ?? "", integration?.EmbeddingModel ?? "",
                    integration?.Provider ?? "", status == "cancelled" ? "cancelled" : "configuration", false, false, DateTimeOffset.UtcNow, 0));
            }
            await trace.Finish(status);
        }
    }

    private async Task<double[][]> EmbedCore(FactorySettings settings, string[] texts, AiRouteTraceRecorder trace, CancellationToken ct)
    {
        if (AiBudgetContext.Current is not null) throw new DomainException("Embedding requests are excluded from cost-budgeted work.");
        var integration = settings.Integrations.FirstOrDefault(i => i.Id == settings.EmbeddingIntegrationId &&
            !string.IsNullOrWhiteSpace(i.EmbeddingModel)) ?? throw new DomainException("Configure an embedding model.");
        if (texts.Length is < 1 or > 16 || texts.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 3000))
            throw new DomainException("Invalid embedding batch.");
        var root = integration.BaseUrl.TrimEnd('/');
        var uri = integration.Provider == "azure-openai"
            ? new Uri(root + "/openai/deployments/" + Uri.EscapeDataString(integration.EmbeddingModel!) +
                "/embeddings?api-version=" + Uri.EscapeDataString(integration.ApiVersion!))
            : new Uri(root + "/embeddings");
        var allowed = config.GetSection("Ai:AllowedHosts").Get<string[]>() ?? ["api.openai.com"];
        var secret = config[$"Ai:Secrets:{integration.SecretId}"];
        if (uri.Scheme != "https" || !allowed.Contains(uri.Host, StringComparer.OrdinalIgnoreCase) || string.IsNullOrEmpty(secret))
            throw new DomainException("Embedding endpoint or credential is not configured.");
        var estimate = ModelTokenCounter.Embedding(integration, texts);
        if (integration.MaxInputTokens is int max && estimate.Tokens > max) throw new DomainException("Embedding batch exceeds the input limit.");
        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        if (integration.Provider == "azure-openai") request.Headers.Add("api-key", secret);
        else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        request.Content = JsonContent.Create(new { model = integration.EmbeddingModel, input = texts });
        int? tokens = null; double? cost = null; string status = "provider-error";
        var started = Environment.TickCount64; var at = DateTimeOffset.UtcNow; var usageId = Guid.NewGuid(); bool sent = false;
        try
        {
            await trace.BeginAttempt(new(usageId, 0, 0, integration.Id, integration.EmbeddingModel!, integration.Provider, at));
            sent = true;
            using var response = await clients.CreateClient("ai").SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) { status = "http-" + (int)response.StatusCode; throw new SemanticProviderException("Embedding request failed."); }
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (json.RootElement.TryGetProperty("usage", out var usage)) tokens = Tokens(usage, "prompt_tokens") ?? Tokens(usage, "total_tokens");
            if (tokens.HasValue && integration.EmbeddingPricePerMillion is double price) cost = tokens.Value * price / 1_000_000;
            var data = json.RootElement.GetProperty("data").EnumerateArray().Select(e => new {
                Index = e.GetProperty("index").GetInt32(), Vector = e.GetProperty("embedding").EnumerateArray().Select(n => n.GetDouble()).ToArray()
            }).OrderBy(x => x.Index).ToArray();
            if (data.Length != texts.Length || !data.Select(x => x.Index).SequenceEqual(Enumerable.Range(0, texts.Length)))
                throw new JsonException();
            status = "succeeded"; return data.Select(x => x.Vector).ToArray();
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        { status = "invalid-response"; throw new SemanticProviderException("Invalid embedding response."); }
        finally
        {
            if (ct.IsCancellationRequested && status != "succeeded") status = "cancelled";
            var duration = Environment.TickCount64 - started;
            await Record(new(usageId, "embedding", integration.Id, integration.EmbeddingModel!, status, at,
                duration, estimate.Tokens, tokens, null, cost, trace.Id, 0, 0, "embedding", estimate.Method));
            await trace.Attempt(new(usageId, 0, 0, integration.Id, integration.EmbeddingModel!, integration.Provider,
                status, sent, false, at, duration));
        }
    }

    private async Task<ExecutionResult> Execute(FactorySettings settings, string task, AiChatMessage[] messages,
        AiToolDefinition[]? tools, CancellationToken ct)
    {
        var trace = new AiRouteTraceRecorder(store, log, task, tools is null ? "text" : "tools");
        await trace.Start();
        string status = "failed";
        try
        {
            var result = await ExecuteCore(settings, task, messages, tools, trace, ct);
            status = "succeeded";
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { status = "cancelled"; throw; }
        finally { await trace.Finish(status); }
    }

    private async Task<ExecutionResult> ExecuteCore(FactorySettings settings, string task, AiChatMessage[] messages,
        AiToolDefinition[]? tools, AiRouteTraceRecorder trace, CancellationToken ct)
    {
        if (!settings.Routes.TryGetValue(task, out var targets) || targets.Length == 0)
            throw new DomainException($"Configure an AI route for {task} first.");
        var allowed = config.GetSection("Ai:AllowedHosts").Get<string[]>() ?? ["api.openai.com"];
        var history = (await store.List<AiUsage>("ai-usage", ct)).Select(x => x.Value).ToArray();
        for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
        {
            var target = targets[targetIndex];
            var integration = settings.Integrations.First(i => i.Id == target.IntegrationId);
            if (tools is not null && !integration.NativeTools)
            {
                await trace.Attempt(new(null, targetIndex, 0, integration.Id, integration.Model, integration.Provider,
                    "unsupported-tools", false, false, DateTimeOffset.UtcNow, 0));
                continue;
            }
            var estimate = ModelTokenCounter.Chat(integration, messages, tools);
            for (var attempt = 0; attempt <= integration.MaxRetries; attempt++)
            {
                var usageId = Guid.NewGuid();
                var started = Environment.TickCount64;
                string status = "configuration";
                int? inputTokens = null, outputTokens = null;
                double? cost = null;
                Stored<AiBudgetReservation>? reservation = null;
                var ledger = new AiBudgetLedger(store);
                bool retry = false, sent = false;
                var delay = TimeSpan.FromMilliseconds(250 * (1 << attempt));
                try
                {
                    if (integration.MaxInputTokens is int max && AiTokenEstimate.Calibrate(estimate.Tokens, history, integration.Id, integration.Model, estimate.Method) > max) { status = "context-limit"; break; }
                    var root = integration.BaseUrl.TrimEnd('/');
                    var uri = integration.Provider == "azure-openai"
                        ? new Uri(root + "/openai/deployments/" + Uri.EscapeDataString(integration.Model) +
                            "/chat/completions?api-version=" + Uri.EscapeDataString(integration.ApiVersion!))
                        : new Uri(root + "/chat/completions");
                    var secret = config[$"Ai:Secrets:{integration.SecretId}"];
                    if (uri.Scheme != "https" || !allowed.Contains(uri.Host, StringComparer.OrdinalIgnoreCase) || string.IsNullOrEmpty(secret))
                        break;
                    if (AiBudgetContext.Current is { } budget)
                    {
                        // Require explicit prices and token caps. Reserve the full configured caps
                        // before sending, including each retry and fallback.
                        var inputBytes = System.Text.Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(messages)) +
                            (tools is null ? 0 : System.Text.Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(tools))) + 1024;
                        if (integration.MaxInputTokens is not int inputCap || inputBytes > inputCap ||
                            integration.MaxOutputTokens is not int outputCap ||
                            integration.InputPricePerMillion is not double inputPrice ||
                            integration.OutputPricePerMillion is not double outputPrice)
                        { status = "budget-configuration"; break; }
                        reservation = await ledger.Reserve(budget, (inputCap * inputPrice + outputCap * outputPrice) / 1_000_000, ct);
                        if (reservation is null) { status = "budget-limit"; break; }
                    }
                    using var request = new HttpRequestMessage(HttpMethod.Post, uri);
                    if (integration.Provider == "azure-openai") request.Headers.Add("api-key", secret);
                    else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
                    var body = new Dictionary<string, object> { ["model"] = integration.Model, ["messages"] = messages.Select(Message) };
                    if (tools is not null)
                        body["tools"] = tools.Select(t => new { type = "function", function = new {
                            name = t.Name, description = t.Description, parameters = t.Parameters } });
                    if (integration.MaxOutputTokens is int limit) body["max_tokens"] = limit;
                    request.Content = JsonContent.Create(body);
                    await trace.BeginAttempt(new(usageId, targetIndex, attempt, integration.Id, integration.Model,
                        integration.Provider, DateTimeOffset.UtcNow));
                    sent = true;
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
                        {
                            status = "succeeded";
                            return new(new(content, [.. calls]), new(usageId, integration.Id, integration.Model, integration.Provider,
                                trace.Id, targetIndex, attempt));
                        }
                        status = "invalid-response";
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
                { status = "provider-error"; retry = true; }
                catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException or FormatException)
                { status = "invalid-response"; }
                finally
                {
                    if (reservation is not null)
                    {
                        try { await ledger.Complete(reservation, cost); }
                        catch (Exception ex) { log.LogWarning("AI budget reservation could not be settled ({Type})", ex.GetType().Name); }
                    }
                    if (ct.IsCancellationRequested && status != "succeeded") status = "cancelled";
                    var duration = Environment.TickCount64 - started;
                    var at = DateTimeOffset.UtcNow;
                    await Record(new(usageId, task, integration.Id, integration.Model, status, at,
                        duration, estimate.Tokens, inputTokens, outputTokens, cost, trace.Id, targetIndex, attempt,
                        tools is null ? "text" : "tools", estimate.Method));
                    await trace.Attempt(new(usageId, targetIndex, attempt, integration.Id, integration.Model, integration.Provider,
                        status, sent, retry && attempt < integration.MaxRetries && !ct.IsCancellationRequested, at, duration));
                }
                if (!retry || attempt == integration.MaxRetries) break;
                await Task.Delay(delay, ct);
            }
        }
        if (AiBudgetContext.Current is not null)
            throw new DomainException("No AI target completed within the preset cost budget. Check token caps, prices and remaining budget.");
        throw new ExternalServiceException($"No configured AI target completed {task}. Check the host allowlist, secrets and provider capabilities.");
    }
}
