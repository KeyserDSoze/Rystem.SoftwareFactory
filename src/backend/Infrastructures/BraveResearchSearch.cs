using Factory.Business;
using Factory.Domains;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace Factory.Infrastructures;

public sealed class BraveResearchSearch(IHttpClientFactory clients, IConfiguration config) : IResearchSearch
{
    public async Task<ResearchSource[]> Search(string query, CancellationToken ct)
    {
        var token = config["Research:BraveToken"];
        if (string.IsNullOrWhiteSpace(token)) throw new DomainException("External search is not configured.");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.search.brave.com/res/v1/web/search");
        request.Content = JsonContent.Create(new { q = query, count = 8 });
        request.Headers.Add("X-Subscription-Token", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        try
        {
            using var response = await clients.CreateClient("research-search").SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) throw new HttpRequestException("Search provider unavailable.");
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > 256_000) throw new HttpRequestException("Search response exceeded the size limit.");
                buffer.Write(chunk, 0, read);
            }
            using var json = JsonDocument.Parse(buffer.ToArray());
            if (!json.RootElement.TryGetProperty("web", out var web) || !web.TryGetProperty("results", out var results) ||
                results.ValueKind != JsonValueKind.Array) return [];
            var sources = new List<ResearchSource>();
            foreach (var result in results.EnumerateArray().Take(8))
            {
                var url = result.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
                var description = result.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
                if (url is null || url.Length > 1000 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                    uri.Scheme != "https" || uri.UserInfo.Length != 0 || uri.IsLoopback || uri.HostNameType != UriHostNameType.Dns ||
                    uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
                    continue;
                var snippet = WebUtility.HtmlDecode(Regex.Replace(description ?? "", "<[^>]{0,300}>", ""));
                if (string.IsNullOrWhiteSpace(snippet) || sources.Any(s => s.Url == url)) continue;
                sources.Add(new(url, snippet.Length > 4000 ? snippet[..4000] : snippet));
            }
            return [.. sources];
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        { throw new HttpRequestException("Search provider unavailable."); }
    }
}
