using Factory.Business;
using Factory.Domains;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Factory.Infrastructures;

public sealed class AiCapabilityProbe(IHttpClientFactory clients, IConfiguration config, IAiRouter router, IDocumentStore store) : IAiCapabilityProbe
{
    private static int? Number(JsonElement root, params string[] names)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        foreach (var name in names)
            if (root.TryGetProperty(name, out var value) && value.TryGetInt32(out int n) && n > 0) return n;
        return null;
    }
    public async Task<AiCapabilitySnapshot> Probe(FactorySettings settings, string integrationId, bool testTools, CancellationToken ct)
    {
        var i = settings.Integrations.FirstOrDefault(x => x.Id == integrationId) ?? throw new DomainException("Integration not found.");
        var allowed = config.GetSection("Ai:AllowedHosts").Get<string[]>() ?? ["api.openai.com"];
        var secret = config[$"Ai:Secrets:{i.SecretId}"];
        var root = i.BaseUrl.TrimEnd('/');
        var host = new Uri(root);
        if (host.Scheme != "https" || !allowed.Contains(host.Host, StringComparer.OrdinalIgnoreCase) || string.IsNullOrEmpty(secret))
            throw new DomainException("The endpoint or credential is not configured.");
        string metadata = "unsupported", tools = "untested";
        int? context = null, output = null;
        // Azure deployment names do not identify a model-catalog entry reliably.
        if (i.Provider != "azure-openai")
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(root + "/models/" + Uri.EscapeDataString(i.Model)));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
            using var response = await clients.CreateClient("ai").SendAsync(request, ct);
            metadata = response.IsSuccessStatusCode ? "available" : "http-" + (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                try
                {
                    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                    context = Number(json.RootElement, "context_window", "context_length", "max_input_tokens");
                    output = Number(json.RootElement, "max_output_tokens", "max_completion_tokens");
                }
                catch (JsonException) { metadata = "invalid-response"; }
            }
        }
        if (testTools && router is IToolAiRouter native)
        {
            var probe = settings with
            {
                Integrations = settings.Integrations.Select(x => x.Id == i.Id
                    ? x with { NativeTools = true, MaxOutputTokens = Math.Min(x.MaxOutputTokens ?? 128, 128), MaxRetries = 0 } : x).ToArray(),
                Routes = new(settings.Routes) { ["copilot"] = [new(i.Id)] }
            };
            var schema = JsonSerializer.SerializeToElement(new { type = "object", properties = new { }, additionalProperties = false });
            try
            {
                var reply = await native.CompleteWithTools(probe, "copilot",
                    [new("user", "Call the capability_check tool now.")], [new("capability_check", "Confirm tool support.", schema)], ct);
                tools = reply.ToolCalls.Any(c => c.Name == "capability_check") ? "confirmed" : "inconclusive";
            }
            catch (Exception ex) when (ex is ExternalServiceException or HttpRequestException ||
                ex is OperationCanceledException && !ct.IsCancellationRequested) { tools = "failed"; }
        }
        var fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(i.BaseUrl + "\n" + i.Model + "\n" + i.Provider + "\n" + i.ApiVersion)));
        var snapshot = new AiCapabilitySnapshot(i.Id, i.Model, DateTimeOffset.UtcNow, metadata, context, output, tools, fingerprint);
        var previous = await store.Get<AiCapabilitySnapshot>("ai-capabilities", i.Id, ct);
        await store.Save("ai-capabilities", i.Id, snapshot, previous?.Revision ?? 0, ct);
        return snapshot;
    }
}
