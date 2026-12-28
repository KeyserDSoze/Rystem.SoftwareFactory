using Factory.Domains;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Factory.Business;

public sealed record WorkerInfo(Guid Id, string Name, string[] Capabilities, DateTimeOffset CreatedAt, bool Enabled);
public sealed record WorkerCredential(WorkerInfo Worker, string Token);

public sealed class WorkerRegistry(IDocumentStore store)
{
    private sealed record Entry(WorkerInfo Worker, string Hash);
    private static readonly string[] Supported = ["dotnet", "react", "ios", "android", "unreal", "blender"];
    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public async Task<WorkerCredential> Create(string name, string[] capabilities, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || capabilities is null ||
            capabilities.Length == 0 || capabilities.Distinct().Count() != capabilities.Length ||
            capabilities.Any(c => !Supported.Contains(c)))
            throw new DomainException("Choose a worker name and supported capabilities.");
        var worker = new WorkerInfo(Guid.NewGuid(), name.Trim(), capabilities, DateTimeOffset.UtcNow, true);
        var token = "sfw_" + worker.Id.ToString("N") + "_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        await store.Save("worker", worker.Id.ToString(), new Entry(worker, Hash(token)), 0, ct);
        return new(worker, token);
    }

    public async Task<WorkerInfo[]> List(CancellationToken ct) =>
        (await store.List<Entry>("worker", ct)).Select(x => x.Value.Worker).ToArray();

    public async Task<WorkerInfo?> Authenticate(string token, CancellationToken ct)
    {
        if (token.Length != 101 || !Regex.IsMatch(token, "^sfw_[a-f0-9]{32}_[a-f0-9]{64}$")) return null;
        if (!Guid.TryParseExact(token.Substring(4, 32), "N", out var id)) return null;
        var entry = await store.Get<Entry>("worker", id.ToString(), ct);
        if (entry is null || !entry.Value.Worker.Enabled) return null;
        return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(Hash(token)), Convert.FromHexString(entry.Value.Hash))
            ? entry.Value.Worker : null;
    }

    public async Task Revoke(Guid id, CancellationToken ct)
    {
        var entry = await store.Get<Entry>("worker", id.ToString(), ct) ?? throw new KeyNotFoundException();
        await store.Save("worker", id.ToString(), entry.Value with { Worker = entry.Value.Worker with { Enabled = false } }, entry.Revision, ct);
    }
}
