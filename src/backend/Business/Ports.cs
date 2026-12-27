using Factory.Domains;

namespace Factory.Business;

public sealed record Stored<T>(T Value, long Revision);

public interface IDocumentStore
{
    Task<Stored<T>?> Get<T>(string kind, string id, CancellationToken ct);
    Task<Stored<T>[]> List<T>(string kind, CancellationToken ct);
    Task<long> Save<T>(string kind, string id, T value, long expectedRevision, CancellationToken ct);
}

public sealed class ConcurrencyException() : Exception("The document changed. Reload and retry.") { }

public sealed record AiUsage(Guid Id, string Task, string IntegrationId, string Model, string Status,
    DateTimeOffset At, long DurationMs, int EstimatedInputTokens, int? InputTokens, int? OutputTokens, double? EstimatedCostUsd);

public interface IAiRouter
{
    Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct);
}

public interface ISettingsReplica
{
    Task Export(string provider, string target, FactorySettings settings, CancellationToken ct);
    Task<FactorySettings> Import(string provider, string target, CancellationToken ct);
}
