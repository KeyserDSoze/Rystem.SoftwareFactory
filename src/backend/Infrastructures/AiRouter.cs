using Factory.Business;
using Factory.Domains;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Factory.Infrastructures;

public sealed class ExternalServiceException(string message) : Exception(message) { }

public sealed class AiRouter(IHttpClientFactory clients, IConfiguration config) : IAiRouter
{
    public async Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
    {
        if (!settings.Routes.TryGetValue(task, out var targets) || targets.Length == 0)
            throw new DomainException($"Configure an AI route for {task} first.");
        var allowed = config.GetSection("Ai:AllowedHosts").Get<string[]>() ?? ["api.openai.com"];
        foreach (var target in targets)
        {
            var integration = settings.Integrations.First(i => i.Id == target.IntegrationId);
            var root = integration.BaseUrl.TrimEnd('/');
            var uri = integration.Provider == "azure-openai"
                ? new Uri(root + "/openai/deployments/" + Uri.EscapeDataString(integration.Model) +
                    "/chat/completions?api-version=" + Uri.EscapeDataString(integration.ApiVersion!))
                : new Uri(root + "/chat/completions");
            var secret = config[$"Ai:Secrets:{integration.SecretId}"];
            if (uri.Scheme != "https" || !allowed.Contains(uri.Host, StringComparer.OrdinalIgnoreCase) || string.IsNullOrEmpty(secret))
                continue;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, uri);
                if (integration.Provider == "azure-openai") request.Headers.Add("api-key", secret);
                else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
                request.Content = JsonContent.Create(new
                {
                    model = integration.Model,
                    messages = new[] { new { role = "system", content = instruction }, new { role = "user", content = input } }
                });
                using var response = await clients.CreateClient("ai").SendAsync(request, ct);
                if (!response.IsSuccessStatusCode) continue;
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                var content = json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                if (!string.IsNullOrWhiteSpace(content)) return content;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException ||
                (ex is OperationCanceledException && !ct.IsCancellationRequested)) { }
        }
        throw new ExternalServiceException($"No configured AI target completed {task}. Check the host allowlist, secrets and provider availability.");
    }
}
