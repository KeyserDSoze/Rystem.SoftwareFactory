namespace Factory.Local;

public static class WorkerEndpoint
{
    public static Uri Parse(string? value, bool allowInsecureHttp = false)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != "https" && !(uri.Scheme == "http" && (uri.IsLoopback || allowInsecureHttp))))
            throw new InvalidOperationException("Use an HTTPS Factory URL or loopback HTTP. Remote HTTP requires --allow-insecure-http.");
        return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }
}
