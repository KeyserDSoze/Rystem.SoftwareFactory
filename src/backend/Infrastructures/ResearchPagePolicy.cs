using Factory.Domains;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Sockets;

namespace Factory.Infrastructures;

public sealed class ResearchPagePolicy
{
    private readonly HashSet<string> hosts;

    public ResearchPagePolicy(IConfiguration configuration)
    {
        hosts = new(StringComparer.OrdinalIgnoreCase);
        foreach (var item in (configuration["Research:AllowedHosts"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (item.Length > 253 || !item.Contains('.') || item.EndsWith('.') ||
                Uri.CheckHostName(item) != UriHostNameType.Dns || item.Any(c => c > 127))
                throw new InvalidOperationException("Research allowed hosts must be exact ASCII DNS names.");
            hosts.Add(item);
        }
    }

    public bool AllowsHost(string host) => hosts.Contains(host);

    public Uri Validate(string url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Length > 2000 ||
            url.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\') ||
            !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Port != 443 || uri.HostNameType != UriHostNameType.Dns ||
            uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 || !AllowsHost(uri.IdnHost))
            throw new DomainException("Use an HTTPS page on an explicitly allowed host.");
        return uri;
    }

    public static bool IsPublic(IPAddress address)
    {
        var b = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork && b.Length == 4)
        {
            return !(b[0] is 0 or 10 or 127 || b[0] >= 224 ||
                b[0] == 100 && b[1] is >= 64 and <= 127 ||
                b[0] == 169 && b[1] == 254 ||
                b[0] == 172 && b[1] is >= 16 and <= 31 ||
                b[0] == 192 && (b[1] == 168 || b[1] == 0 && b[2] is 0 or 2 || b[1] == 88 && b[2] == 99) ||
                b[0] == 198 && (b[1] is 18 or 19 || b[1] == 51 && b[2] == 100) ||
                b[0] == 203 && b[1] == 0 && b[2] == 113);
        }
        // Permit global unicast only. Exclude transition and documentation ranges.
        return address.AddressFamily == AddressFamily.InterNetworkV6 && b.Length == 16 &&
            address.ScopeId == 0 && (b[0] & 0xe0) == 0x20 &&
            !(b[0] == 0x20 && b[1] == 0x02) &&
            !(b[0] == 0x20 && b[1] == 0x01 && (b[2] <= 0x01 || b[2] == 0x0d && b[3] == 0xb8)) &&
            !(b[0] == 0x3f && b[1] == 0xff && (b[2] & 0xf0) == 0);
    }

    public static IPAddress[] ValidateAddresses(IPAddress[] addresses)
    {
        if (addresses.Length == 0 || addresses.Any(a => !IsPublic(a)))
            throw new HttpRequestException("Research destination is not public.");
        return addresses;
    }
}
