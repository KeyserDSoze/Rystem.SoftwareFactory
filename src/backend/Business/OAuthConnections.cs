namespace Factory.Business;

public sealed record OAuthConnectionStatus(string Provider, bool Configured, bool Connected, DateTimeOffset? ExpiresAt);
public sealed record OAuthAuthorization(string Url, DateTimeOffset ExpiresAt);

// Tokens stay on the server and are never returned by the HTTP API.
public interface IOAuthConnections
{
    Task<OAuthConnectionStatus[]> Status(CancellationToken ct);
    Task<OAuthAuthorization> Begin(string provider, CancellationToken ct);
    Task Complete(string provider, string state, string? code, bool denied, CancellationToken ct);
    Task Disconnect(string provider, CancellationToken ct);
    Task<string?> AccessToken(string provider, CancellationToken ct);
}
