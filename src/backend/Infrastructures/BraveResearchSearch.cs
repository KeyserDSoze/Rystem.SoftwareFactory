using Factory.Business;
using Factory.Domains;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Factory.Infrastructures;

public sealed class ResearchSearchFailure(bool retryable) : HttpRequestException("Search provider unavailable.")
{
    public bool Retryable { get; } = retryable;
}

public interface IResearchSearchProvider : IResearchSearch
{
    string Id { get; }
    bool Configured { get; }
}

// The provider order is an explicit server-side opt-in to sharing queries.
public sealed class ResearchSearchRouter(IConfiguration config, IEnumerable<IResearchSearchProvider> providers)
    : IResearchSearch, IResearchSearchCatalog
{
    private IResearchSearchProvider[] Ordered()
    {
        var order = (config["Research:SearchProviders"] ?? "brave").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var available = providers.ToDictionary(p => p.Id, StringComparer.Ordinal);
        if (order.Length == 0 || order.Distinct(StringComparer.Ordinal).Count() != order.Length ||
            order.Any(id => !available.ContainsKey(id))) throw new DomainException("Invalid research provider order.");
        return order.Select(id => available[id]).Where(p => p.Configured).ToArray();
    }
    public string[] Providers() => Ordered().Select(p => p.Id).ToArray();

    public async Task<ResearchSource[]> Search(string query, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return await SearchOrdered(query, Ordered(), ct);
    }

    public async Task<ResearchSource[]> SearchAuthorized(string query, string[] approved, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var ordered = Ordered();
        if (!ordered.Select(p => p.Id).SequenceEqual(approved, StringComparer.Ordinal))
            throw new DomainException("Search providers changed. Review the provider order again.");
        return await SearchOrdered(query, ordered, ct);
    }

    private static async Task<ResearchSource[]> SearchOrdered(string query, IResearchSearchProvider[] ordered, CancellationToken ct)
    {
        if (ordered.Length == 0) throw new DomainException("External search is not configured.");
        foreach (var provider in ordered)
        {
            ct.ThrowIfCancellationRequested();
            try { return await provider.Search(query, ct); }
            catch (ResearchSearchFailure ex) when (ex.Retryable) { }
            catch (ResearchSearchFailure) { throw new HttpRequestException("Search request was rejected."); }
            catch (HttpRequestException) { }
            catch (IOException) { }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        }
        ct.ThrowIfCancellationRequested();
        throw new HttpRequestException("Search providers unavailable.");
    }
}

internal static class ResearchSearchHttp
{
    internal static async Task<JsonDocument> Send(IHttpClientFactory clients, HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            using var response = await clients.CreateClient("research-search").SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                int status = (int)response.StatusCode;
                throw new ResearchSearchFailure(status is 401 or 403 or 408 or 429 || status >= 500);
            }
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > 256_000) throw new ResearchSearchFailure(true);
                buffer.Write(chunk, 0, read);
            }
            var json = JsonDocument.Parse(buffer.ToArray());
            if (json.RootElement.ValueKind != JsonValueKind.Object)
            {
                json.Dispose(); throw new ResearchSearchFailure(true);
            }
            return json;
        }
        catch (JsonException) { throw new ResearchSearchFailure(true); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new ResearchSearchFailure(true); }
    }

    internal static ResearchSource[] Sources(JsonElement results, string descriptionField, string provider)
    {
        if (results.ValueKind != JsonValueKind.Array) throw new ResearchSearchFailure(true);
        var sources = new List<ResearchSource>();
        foreach (var result in results.EnumerateArray().Take(8))
        {
            if (result.ValueKind != JsonValueKind.Object) continue;
            var url = result.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
            var description = result.TryGetProperty(descriptionField, out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
            if (url is null || url.Length > 1000 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.IsLoopback ||
                uri.HostNameType != UriHostNameType.Dns || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith('.')) continue;
            var snippet = WebUtility.HtmlDecode(Regex.Replace(description ?? "", "<[^>]{0,300}>", "", RegexOptions.None, TimeSpan.FromSeconds(1)));
            if (string.IsNullOrWhiteSpace(snippet) || sources.Any(s => s.Url == url)) continue;
            sources.Add(new(url, snippet.Length > 4000 ? snippet[..4000] : snippet, provider));
        }
        return [.. sources];
    }
}

public sealed class BraveResearchSearch(IHttpClientFactory clients, IConfiguration config) : IResearchSearchProvider
{
    public string Id => "brave";
    public bool Configured => !string.IsNullOrWhiteSpace(config["Research:BraveToken"]);
    public async Task<ResearchSource[]> Search(string query, CancellationToken ct)
    {
        if (!Configured) throw new DomainException("Brave search is not configured.");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.search.brave.com/res/v1/web/search");
        request.Content = JsonContent.Create(new { q = query, count = 8 });
        request.Headers.Add("X-Subscription-Token", config["Research:BraveToken"]);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var json = await ResearchSearchHttp.Send(clients, request, ct);
        if (!json.RootElement.TryGetProperty("web", out var web)) return [];
        if (web.ValueKind != JsonValueKind.Object || !web.TryGetProperty("results", out var results))
            throw new ResearchSearchFailure(true);
        return ResearchSearchHttp.Sources(results, "description", Id);
    }
}

public sealed class TavilyResearchSearch(IHttpClientFactory clients, IConfiguration config) : IResearchSearchProvider
{
    public string Id => "tavily";
    public bool Configured => !string.IsNullOrWhiteSpace(config["Research:TavilyToken"]);
    public async Task<ResearchSource[]> Search(string query, CancellationToken ct)
    {
        if (!Configured) throw new DomainException("Tavily search is not configured.");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.tavily.com/search");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["Research:TavilyToken"]);
        request.Content = JsonContent.Create(new { query, max_results = 8, search_depth = "basic",
            include_answer = false, include_raw_content = false, auto_parameters = false });
        using var json = await ResearchSearchHttp.Send(clients, request, ct);
        if (!json.RootElement.TryGetProperty("results", out var results)) throw new ResearchSearchFailure(true);
        return ResearchSearchHttp.Sources(results, "content", Id);
    }
}
