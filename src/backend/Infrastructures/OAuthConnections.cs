using Factory.Business;
using Factory.Domains;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Factory.Infrastructures;

public sealed class OAuthConnections(IDocumentStore store, IHttpClientFactory clients, IConfiguration config) : IOAuthConnections
{
    private sealed record Provider(string Authorize, string Token, string Scope);
    private sealed record Pending(string Hash, string Verifier, DateTimeOffset ExpiresAt, bool Used, long Generation);
    private sealed record Connection(string? Secret, DateTimeOffset? ExpiresAt, string? Lease, DateTimeOffset? LeaseUntil, long Generation = 0);
    private sealed record Tokens(string Access, string? Refresh, DateTimeOffset? ExpiresAt);
    private static readonly string[] Names = ["github", "google", "onedrive"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static Provider Definition(string name) => name switch
    {
        "github" => new("https://github.com/login/oauth/authorize", "https://github.com/login/oauth/access_token", "repo offline_access"),
        "google" => new("https://accounts.google.com/o/oauth2/v2/auth", "https://oauth2.googleapis.com/token", "https://www.googleapis.com/auth/drive"),
        "onedrive" => new("https://login.microsoftonline.com/common/oauth2/v2.0/authorize",
            "https://login.microsoftonline.com/common/oauth2/v2.0/token", "https://graph.microsoft.com/Files.ReadWrite offline_access"),
        _ => throw new DomainException("Unknown OAuth provider.")
    };

    private (string Id, string Secret, string Redirect, byte[] Key) Settings(string name)
    {
        _ = Definition(name);
        string? id = config[$"OAuth:{name}:ClientId"], secret = config[$"OAuth:{name}:ClientSecret"],
            redirect = config[$"OAuth:{name}:RedirectUri"], key = config["OAuth:EncryptionKey"];
        byte[] bytes;
        try { bytes = Convert.FromBase64String(key ?? ""); } catch (FormatException) { bytes = []; }
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(secret) || bytes.Length != 32 ||
            !Uri.TryCreate(redirect, UriKind.Absolute, out var uri) || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            !(uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback) ||
            !uri.AbsolutePath.EndsWith($"/api/oauth/{name}/callback", StringComparison.Ordinal))
            throw new DomainException("Configure the OAuth client, callback and 32-byte encryption key on the server.");
        return (id, secret, redirect!, bytes);
    }
    private static string B64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static string Hash(string value) => B64(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string Protect<T>(T value, byte[] key, string purpose)
    {
        byte[] nonce = RandomNumberGenerator.GetBytes(12), plain = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        byte[] cipher = new byte[plain.Length], tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plain, cipher, tag, Encoding.UTF8.GetBytes(purpose));
        return Convert.ToBase64String([.. nonce, .. tag, .. cipher]);
    }
    private static T Unprotect<T>(string value, byte[] key, string purpose)
    {
        try
        {
            var bytes = Convert.FromBase64String(value);
            if (bytes.Length < 28) throw new CryptographicException();
            byte[] plain = new byte[bytes.Length - 28];
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(bytes.AsSpan(0, 12), bytes.AsSpan(28), bytes.AsSpan(12, 16), plain, Encoding.UTF8.GetBytes(purpose));
            return JsonSerializer.Deserialize<T>(plain, Json) ?? throw new CryptographicException();
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or JsonException)
        { throw new DomainException("OAuth credentials cannot be decrypted. Reconnect with the configured key."); }
    }
    private static string Query(Dictionary<string, string> fields) => string.Join("&", fields.Select(kv =>
        Uri.EscapeDataString(kv.Key) + "=" + Uri.EscapeDataString(kv.Value)));

    public async Task<OAuthConnectionStatus[]> Status(CancellationToken ct)
    {
        var result = new List<OAuthConnectionStatus>();
        foreach (var name in Names)
        {
            bool configured;
            try { _ = Settings(name); configured = true; } catch (DomainException) { configured = false; }
            var item = await store.Get<Connection>("oauth-connection", name, ct);
            result.Add(new(name, configured, item?.Value.Secret is not null, item?.Value.ExpiresAt));
        }
        return [.. result];
    }

    public async Task<OAuthAuthorization> Begin(string provider, CancellationToken ct)
    {
        var settings = Settings(provider); var definition = Definition(provider);
        string state = B64(RandomNumberGenerator.GetBytes(32)), verifier = B64(RandomNumberGenerator.GetBytes(32));
        var expires = DateTimeOffset.UtcNow.AddMinutes(10);
        var (item, lease) = await Lock(provider, ct);
        long generation = checked(item.Value.Generation + 1);
        try
        {
            await store.Save("oauth-connection", provider, item.Value with { Generation = generation }, item.Revision, ct);
            var previous = await store.Get<Pending>("oauth-state", provider, ct);
            await store.Save("oauth-state", provider, new Pending(Hash(state),
                Protect(verifier, settings.Key, "state:" + provider), expires, false, generation), previous?.Revision ?? 0, ct);
        }
        finally { await Unlock(provider, lease); }
        var fields = new Dictionary<string, string>
        {
            ["client_id"] = settings.Id, ["redirect_uri"] = settings.Redirect, ["state"] = state,
            ["scope"] = config[$"OAuth:{provider}:Scopes"] ?? definition.Scope
        };
        if (provider != "google") { fields["code_challenge"] = Hash(verifier); fields["code_challenge_method"] = "S256"; }
        if (provider != "github") fields["response_type"] = "code";
        if (provider == "google") { fields["access_type"] = "offline"; fields["prompt"] = "consent"; }
        return new(definition.Authorize + "?" + Query(fields), expires);
    }

    private async Task<Tokens> Exchange(string provider, Dictionary<string, string> fields, string? previousRefresh, CancellationToken ct)
    {
        var settings = Settings(provider);
        fields["client_id"] = settings.Id; fields["client_secret"] = settings.Secret;
        using var request = new HttpRequestMessage(HttpMethod.Post, Definition(provider).Token);
        request.Headers.Accept.ParseAdd("application/json");
        request.Content = new FormUrlEncodedContent(fields);
        using var response = await clients.CreateClient("oauth").SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw new ExternalServiceException("OAuth token exchange failed. Reconnect the provider.");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = json.RootElement;
        string? Field(string key) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(key, out var v) &&
            v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        var access = Field("access_token"); var refresh = Field("refresh_token") ?? previousRefresh;
        if (string.IsNullOrWhiteSpace(access) || Field("error") is not null ||
            Field("token_type") is string type && !type.Equals("bearer", StringComparison.OrdinalIgnoreCase))
            throw new ExternalServiceException("OAuth token exchange failed. Reconnect the provider.");
        DateTimeOffset? expiry = null;
        if (root.TryGetProperty("expires_in", out var seconds) && seconds.TryGetInt32(out int n) && n > 0 && n <= 31536000)
            expiry = DateTimeOffset.UtcNow.AddSeconds(n);
        return new(access, refresh, expiry);
    }

    public async Task Complete(string provider, string state, string? code, bool denied, CancellationToken ct)
    {
        var settings = Settings(provider);
        var pending = await store.Get<Pending>("oauth-state", provider, ct);
        if (state.Length is < 32 or > 100 || pending is null || pending.Value.Used || pending.Value.ExpiresAt <= DateTimeOffset.UtcNow ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Hash(state)), Encoding.UTF8.GetBytes(pending.Value.Hash)))
            throw new DomainException("OAuth state is invalid or expired. Start a new connection.");
        await store.Save("oauth-state", provider, pending.Value with { Used = true }, pending.Revision, ct);
        if (denied || string.IsNullOrWhiteSpace(code) || code.Length > 4096)
            throw new DomainException("Authorization was denied or incomplete.");
        var connection = await store.Get<Connection>("oauth-connection", provider, ct);
        if (connection?.Value.Generation != pending.Value.Generation)
            throw new DomainException("This OAuth connection was superseded or disconnected.");
        var verifier = Unprotect<string>(pending.Value.Verifier, settings.Key, "state:" + provider);
        var exchange = new Dictionary<string, string> { ["grant_type"] = "authorization_code", ["code"] = code,
            ["redirect_uri"] = settings.Redirect };
        if (provider != "google") exchange["code_verifier"] = verifier;
        var tokens = await Exchange(provider, exchange, null, ct);
        var (item, lease) = await Lock(provider, ct);
        try
        {
            if (item.Value.Generation != pending.Value.Generation)
                throw new DomainException("This OAuth connection was superseded or disconnected.");
            await store.Save("oauth-connection", provider, new Connection(Protect(tokens, settings.Key, "token:" + provider),
                tokens.ExpiresAt, null, null, checked(item.Value.Generation + 1)), item.Revision, ct);
        }
        finally { await Unlock(provider, lease); }
    }

    // CAS lease serializes refresh-token rotation across API replicas.
    private async Task<(Stored<Connection> Item, string Lease)> Lock(string provider, CancellationToken ct)
    {
        for (int attempt = 0; attempt < 100; attempt++)
        {
            var current = await store.Get<Connection>("oauth-connection", provider, ct);
            var value = current?.Value ?? new(null, null, null, null);
            if (value.LeaseUntil > DateTimeOffset.UtcNow) { await Task.Delay(200, ct); continue; }
            var lease = Guid.NewGuid().ToString("N");
            var locked = value with { Lease = lease, LeaseUntil = DateTimeOffset.UtcNow.AddSeconds(60) };
            try { return (new(locked, await store.Save("oauth-connection", provider, locked, current?.Revision ?? 0, ct)), lease); }
            catch (ConcurrencyException) { }
        }
        throw new DomainException("OAuth connection is busy. Retry shortly.");
    }
    private async Task Unlock(string provider, string lease)
    {
        var current = await store.Get<Connection>("oauth-connection", provider, CancellationToken.None);
        if (current?.Value.Lease != lease) return;
        try { await store.Save("oauth-connection", provider, current.Value with { Lease = null, LeaseUntil = null }, current.Revision, CancellationToken.None); }
        catch (ConcurrencyException) { }
    }

    public async Task Disconnect(string provider, CancellationToken ct)
    {
        _ = Definition(provider);
        var (item, lease) = await Lock(provider, ct);
        try { await store.Save("oauth-connection", provider, new Connection(null, null, null, null, checked(item.Value.Generation + 1)), item.Revision, ct); }
        finally { await Unlock(provider, lease); }
    }

    public async Task<string?> AccessToken(string provider, CancellationToken ct)
    {
        _ = Definition(provider);
        var existing = await store.Get<Connection>("oauth-connection", provider, ct);
        if (existing?.Value.Secret is null) return null;
        var settings = Settings(provider);
        if (existing.Value.ExpiresAt is null || existing.Value.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
            return Unprotect<Tokens>(existing.Value.Secret, settings.Key, "token:" + provider).Access;
        var (item, lease) = await Lock(provider, ct);
        try
        {
            if (item.Value.Secret is null) return null;
            var tokens = Unprotect<Tokens>(item.Value.Secret, settings.Key, "token:" + provider);
            if (tokens.ExpiresAt is null || tokens.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1)) return tokens.Access;
            if (string.IsNullOrWhiteSpace(tokens.Refresh)) throw new DomainException("OAuth session expired. Reconnect the provider.");
            var fields = new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = tokens.Refresh };
            if (provider == "onedrive") fields["scope"] = config[$"OAuth:{provider}:Scopes"] ?? Definition(provider).Scope;
            var renewed = await Exchange(provider, fields, tokens.Refresh, ct);
            await store.Save("oauth-connection", provider, new Connection(Protect(renewed, settings.Key, "token:" + provider),
                renewed.ExpiresAt, null, null, item.Value.Generation), item.Revision, ct);
            return renewed.Access;
        }
        finally { await Unlock(provider, lease); }
    }
}
