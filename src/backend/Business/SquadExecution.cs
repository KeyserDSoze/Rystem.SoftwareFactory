using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Factory.Domains;

namespace Factory.Business;

public sealed record AiCheckpoint(Guid ProjectId, long ProjectRevision, string Task, string RoleId,
    int Round, DateTimeOffset CompletedAt, string Output, AiExecutionSource? Source = null);
public sealed record CheckpointInfo(long ProjectRevision, string Task, string RoleId, int Round,
    DateTimeOffset CompletedAt, AiExecutionSource? Source = null);

public sealed class SquadExecution(IDocumentStore store, IAiRouter ai)
{
    private static string Digest<T>(T value) => Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));

    private async Task<Stored<AiCheckpoint>?> Checkpoint(string key, string legacyKey, CancellationToken ct)
    {
        var current = await store.Get<AiCheckpoint>("ai-checkpoint", key, ct);
        if (current is not null) return current;
        // An alias preserves the original checkpoint and its timestamp without
        // double-counting it in history or the autopilot's call budget.
        var alias = await store.Get<string>("ai-checkpoint-alias", key, ct);
        if (alias is null)
        {
            var legacy = await store.Get<AiCheckpoint>("ai-checkpoint", legacyKey, ct);
            if (legacy is null) return null;
            try
            {
                await store.Save("ai-checkpoint-alias", key, legacyKey, 0, ct);
                return legacy;
            }
            catch (ConcurrencyException)
            {
                alias = await store.Get<string>("ai-checkpoint-alias", key, ct);
            }
        }
        return alias is null ? null : await store.Get<AiCheckpoint>("ai-checkpoint", alias.Value, ct);
    }

    public static (RoleProfile[] Roles, int Rounds) Plan(FactorySettings settings, string task)
    {
        var squad = (settings.Squads ?? []).FirstOrDefault(s => s.Task == task);
        return squad is null
            ? (settings.Roles.Where(r => r.Task == task && r.IncludeInDefaultSquads).Take(12).ToArray(), 1)
            : (squad.RoleIds.Select(id => settings.Roles.Single(r => r.Id == id)).ToArray(), squad.Rounds);
    }

    // Interactive turns use the same role routing, without caching conversations as project checkpoints.
    public async Task<string> RunInteractive(FactorySettings settings, string task, string instruction, string input,
        CancellationToken ct)
    {
        var (roles, rounds) = Plan(settings, task);
        if (roles.Length == 0) return await ai.Complete(settings, task, instruction, input, ct);
        string response = "";
        for (var round = 1; round <= rounds; round++)
        foreach (var role in roles)
        {
            if (input.Length > 500_000) throw new DomainException("AI context is too large.");
            var routed = role.Targets is { Length: > 0 }
                ? settings with { Routes = new(settings.Routes) { [task] = role.Targets } } : settings;
            response = await ai.Complete(routed, task, instruction + "\nRole: " + role.Instructions +
                "\nUse output language: " + settings.Language + ". Keep JSON keys unchanged.", input, ct);
            if (response.Length > 200_000) throw new DomainException("AI response exceeded the limit.");
            input += "\nRole draft " + role.Id + " round " + round + ":\n" + response;
        }
        return response;
    }

    public async Task<string> Run(FactorySettings settings, string task, string instruction, string input,
        Guid projectId, long revision, CancellationToken ct)
    {
        var (roles, rounds) = Plan(settings, task);
        if (roles.Length == 0) roles = [new RoleProfile(task, "Complete the requested task.", task)];
        string response = "";
        for (var round = 1; round <= rounds; round++)
        foreach (var role in roles)
        {
            if (input.Length > 500_000) throw new DomainException("AI context is too large. Reduce the project context.");
            var routed = role.Targets is { Length: > 0 }
                ? settings with { Routes = new(settings.Routes) { [task] = role.Targets } } : settings;
            var prompt = instruction + "\nRole: " + role.Instructions +
                "\nUse output language: " + settings.Language + ". Keep JSON keys unchanged.";
            // Routing controls how a request is served. A completed response
            // remains reusable when only the provider or its limits change.
            var key = Digest(new { version = 2, projectId, revision, task, role.Id, round, prompt, input });
            var legacyKey = Digest(new { projectId, revision, task, role.Id, round, routed, prompt, input });
            var cached = await Checkpoint(key, legacyKey, ct);
            if (cached is not null) response = cached.Value.Output;
            else
            {
                AiExecutionSource? source = null;
                if (ai is IProvenanceAiRouter traced)
                {
                    var completion = await traced.CompleteWithProvenance(routed, task, prompt, input, ct);
                    response = completion.Text;
                    source = completion.Source;
                }
                else response = await ai.Complete(routed, task, prompt, input, ct);
                if (response.Length > 200_000) throw new DomainException("AI response exceeded the checkpoint limit.");
                var checkpoint = new AiCheckpoint(projectId, revision, task, role.Id, round, DateTimeOffset.UtcNow, response, source);
                try { await store.Save("ai-checkpoint", key, checkpoint, 0, ct); }
                catch (ConcurrencyException)
                {
                    response = (await store.Get<AiCheckpoint>("ai-checkpoint", key, ct))?.Value.Output
                        ?? throw new ConcurrencyException();
                }
            }
            input += "\nCompleted role " + role.Id + " round " + round + ":\n" + response;
        }
        return response;
    }

    public async Task<CheckpointInfo[]> History(Guid id, CancellationToken ct) =>
        (await store.List<AiCheckpoint>("ai-checkpoint", ct)).Select(x => x.Value)
        .Where(x => x.ProjectId == id).OrderBy(x => x.CompletedAt)
        .Select(x => new CheckpointInfo(x.ProjectRevision, x.Task, x.RoleId, x.Round, x.CompletedAt, x.Source)).ToArray();
}
