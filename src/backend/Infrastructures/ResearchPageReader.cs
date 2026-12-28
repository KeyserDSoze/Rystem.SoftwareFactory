using Factory.Business;
using Factory.Domains;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace Factory.Infrastructures;

public static class ResearchPageTransport
{
    public static readonly HttpRequestOptionsKey<bool> PrivateRequest = new("Factory.ResearchPage");

    public static SocketsHttpHandler Create(ResearchPagePolicy policy) => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        MaxResponseHeadersLength = 32,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        ConnectCallback = async (context, ct) =>
        {
            var endpoint = context.DnsEndPoint;
            if (endpoint.Port != 443 || !policy.AllowsHost(endpoint.Host))
                throw new HttpRequestException("Research destination is not allowed.");
            var addresses = ResearchPagePolicy.ValidateAddresses(await Dns.GetHostAddressesAsync(endpoint.Host, ct));
            foreach (var address in addresses)
            {
                var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    // The HTTP handler performs TLS with the original hostname.
                    await socket.ConnectAsync(new IPEndPoint(address, 443), ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (SocketException) { socket.Dispose(); }
                catch { socket.Dispose(); throw; }
            }
            throw new HttpRequestException("Research destination could not be reached.");
        }
    };
}

public sealed class ResearchPageReader(IHttpClientFactory clients, ResearchPagePolicy policy) : IResearchPageReader
{
    private const int MaxBytes = 256_000;
    private const int MaxText = 4000;

    public async Task<ResearchSource> Read(string url, CancellationToken ct)
    {
        var uri = policy.Validate(url);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri)
        {
            Version = HttpVersion.Version11,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact
        };
        request.Options.Set(ResearchPageTransport.PrivateRequest, true);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));
        try
        {
            using var response = await clients.CreateClient("research-page").SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentEncoding.Count > 0)
                throw new HttpRequestException("Research page returned an unsupported response.");
            var type = response.Content.Headers.ContentType;
            var mediaType = type?.MediaType?.ToLowerInvariant();
            if (mediaType is not ("text/html" or "text/plain") ||
                response.Content.Headers.ContentLength > MaxBytes)
                throw new HttpRequestException("Research page type or size is unsupported.");
            var charset = type!.CharSet?.Trim('"').ToLowerInvariant();
            var encoding = charset switch
            {
                null or "" or "utf-8" or "utf8" => Encoding.UTF8,
                "us-ascii" => Encoding.ASCII,
                "iso-8859-1" => Encoding.Latin1,
                _ => throw new HttpRequestException("Research page encoding is unsupported.")
            };
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int count;
            while ((count = await stream.ReadAsync(chunk, timeout.Token)) > 0)
            {
                if (buffer.Length + count > MaxBytes) throw new HttpRequestException("Research page exceeded the size limit.");
                buffer.Write(chunk, 0, count);
            }
            var content = encoding.GetString(buffer.ToArray());
            if (mediaType == "text/html") content = HtmlText(content);
            content = Regex.Replace(content, @"\s+", " ", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)).Trim();
            if (content.Length == 0) throw new HttpRequestException("Research page contained no readable text.");
            return new(uri.AbsoluteUri, content.Length <= MaxText ? content : content[..MaxText]);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new HttpRequestException("Research page request timed out."); }
    }

    // Extract text without executing markup or loading subresources. This is
    // deliberately a limited HTML reader, not a browser or layout engine.
    private static string HtmlText(string html)
    {
        var output = new StringBuilder();
        for (int i = 0; i < html.Length;)
        {
            if (html.AsSpan(i).StartsWith("<!--", StringComparison.Ordinal))
            {
                int end = html.IndexOf("-->", i + 4, StringComparison.Ordinal);
                if (end < 0) break;
                i = end + 3;
                continue;
            }
            if (html[i] != '<') { output.Append(html[i++]); continue; }
            int tagEnd = TagEnd(html, i + 1);
            if (tagEnd < 0) break;
            int start = i + 1;
            while (start < tagEnd && char.IsWhiteSpace(html[start])) start++;
            int nameEnd = start;
            while (nameEnd < tagEnd && char.IsLetterOrDigit(html[nameEnd])) nameEnd++;
            string name = html[start..nameEnd].ToLowerInvariant();
            i = tagEnd + 1;
            if (name is "script" or "style" or "noscript" or "svg" or "head")
            {
                string close = "</" + name;
                int end = i;
                while (true)
                {
                    end = html.IndexOf(close, end, StringComparison.OrdinalIgnoreCase);
                    if (end < 0) return WebUtility.HtmlDecode(output.ToString());
                    int after = end + close.Length;
                    if (after < html.Length && (html[after] == '>' || char.IsWhiteSpace(html[after]))) break;
                    end = after;
                }
                int closeEnd = TagEnd(html, end + close.Length);
                if (closeEnd < 0) break;
                i = closeEnd + 1;
            }
            output.Append(' ');
        }
        return WebUtility.HtmlDecode(output.ToString());
    }

    private static int TagEnd(string html, int start)
    {
        char quote = '\0';
        for (int i = start; i < html.Length; i++)
        {
            char c = html[i];
            if (quote != '\0') { if (c == quote) quote = '\0'; }
            else if (c is '\'' or '"') quote = c;
            else if (c == '>') return i;
        }
        return -1;
    }
}
