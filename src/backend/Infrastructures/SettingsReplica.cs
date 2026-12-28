using Factory.Business;
using Factory.Domains;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Factory.Infrastructures;

public sealed class SettingsReplica(IHttpClientFactory clients, IConfiguration config, IOAuthConnections? oauth = null) : ISettingsReplica
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private async Task<(HttpClient Client, string Token)> Client(string provider, CancellationToken ct)
    {
        if (provider is not ("github" or "google" or "onedrive")) throw new DomainException("Unknown settings provider.");
        var token = (oauth is null ? null : await oauth.AccessToken(provider, ct)) ?? config[$"Replicas:{provider}:Token"];
        if (string.IsNullOrWhiteSpace(token)) throw new DomainException($"Configure the server token for {provider}.");
        return (clients.CreateClient("replicas"), token);
    }

    private static HttpRequestMessage Request(HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd("Rystem-SoftwareFactory");
        return request;
    }

    private static string Target(string provider, string target)
    {
        if (provider == "github")
        {
            if (!Regex.IsMatch(target, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$") || target.Split('/').Any(s => s is "." or ".."))
                throw new DomainException("Use an owner/repository target.");
            return $"https://api.github.com/repos/{target}/contents/software-factory.settings.json";
        }
        if (!Regex.IsMatch(target, @"^[A-Za-z0-9_-]{1,200}$"))
            throw new DomainException("Use an existing provider file ID.");
        return provider == "google"
            ? $"https://www.googleapis.com/drive/v3/files/{target}"
            : $"https://graph.microsoft.com/v1.0/me/drive/items/{target}/content";
    }

    public async Task<FactorySettings> Import(string provider, string target, CancellationToken ct)
    {
        var (client, token) = await Client(provider, ct);
        var url = Target(provider, target);
        if (provider == "google") url += "?alt=media";
        using var request = Request(HttpMethod.Get, url, token);
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw new ExternalServiceException($"Settings read failed ({(int)response.StatusCode}).");
        var content = await response.Content.ReadAsStringAsync(ct);
        if (provider == "github")
        {
            using var envelope = JsonDocument.Parse(content);
            content = Encoding.UTF8.GetString(Convert.FromBase64String(envelope.RootElement.GetProperty("content").GetString()!.Replace("\n", "")));
        }
        try
        {
            var settings = JsonSerializer.Deserialize<FactorySettings>(content, Json) ?? throw new JsonException();
            settings.Validate();
            return settings;
        }
        catch (JsonException) { throw new DomainException("The remote settings file is invalid."); }
    }

    public async Task Export(string provider, string target, FactorySettings settings, CancellationToken ct)
    {
        settings.Validate();
        var (client, token) = await Client(provider, ct);
        var url = Target(provider, target);
        var content = JsonSerializer.Serialize(settings, Json);
        if (provider == "github")
        {
            using var get = Request(HttpMethod.Get, url, token);
            using var existing = await client.SendAsync(get, ct);
            string? sha = null;
            if (existing.IsSuccessStatusCode)
            {
                using var json = JsonDocument.Parse(await existing.Content.ReadAsStringAsync(ct));
                sha = json.RootElement.GetProperty("sha").GetString();
            }
            else if (existing.StatusCode != HttpStatusCode.NotFound)
                throw new ExternalServiceException($"Settings lookup failed ({(int)existing.StatusCode}).");
            using var put = Request(HttpMethod.Put, url, token);
            put.Content = JsonContent.Create(new { message = "Update Software Factory settings", content = Convert.ToBase64String(Encoding.UTF8.GetBytes(content)), sha });
            using var response = await client.SendAsync(put, ct);
            if (!response.IsSuccessStatusCode) throw new ExternalServiceException($"Settings export failed ({(int)response.StatusCode}).");
            return;
        }
        using var upload = Request(provider == "google" ? HttpMethod.Patch : HttpMethod.Put,
            provider == "google" ? url.Replace("/drive/v3/", "/upload/drive/v3/") + "?uploadType=media" : url, token);
        upload.Content = new StringContent(content, Encoding.UTF8, "application/json");
        using var result = await client.SendAsync(upload, ct);
        if (!result.IsSuccessStatusCode) throw new ExternalServiceException($"Settings export failed ({(int)result.StatusCode}).");
    }
}
