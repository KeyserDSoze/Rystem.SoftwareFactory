using Factory.Domains;

namespace Factory.Business;

public sealed record Stored<T>(T Value, long Revision);
public sealed record DocumentUpdate<T>(string Id, T Value, long Revision, string? Kind = null);

public interface IDocumentStore
{
    Task<Stored<T>?> Get<T>(string kind, string id, CancellationToken ct);
    Task<Stored<T>[]> List<T>(string kind, CancellationToken ct);
    Task<long> Save<T>(string kind, string id, T value, long expectedRevision, CancellationToken ct);
    // Atomically writes documents. Revision zero creates only if absent.
    Task SaveMany<T>(string kind, DocumentUpdate<T>[] updates, CancellationToken ct);
}

public sealed class ConcurrencyException() : Exception("The document changed. Reload and retry.") { }

public sealed record AiUsage(Guid Id, string Task, string IntegrationId, string Model, string Status,
    DateTimeOffset At, long DurationMs, int EstimatedInputTokens, int? InputTokens, int? OutputTokens, double? EstimatedCostUsd,
    Guid? RequestId = null, int? TargetIndex = null, int? AttemptIndex = null, string? Mode = null, string? EstimateMethod = null);

public sealed record AiRouteAttempt(Guid? UsageId, int TargetIndex, int AttemptIndex, string IntegrationId,
    string Model, string Provider, string Status, bool Sent, bool RetryScheduled, DateTimeOffset At, long DurationMs);
// Persisted before dispatch. A crash can leave delivery to the provider unknown.
public sealed record AiPendingAttempt(Guid UsageId, int TargetIndex, int AttemptIndex, string IntegrationId,
    string Model, string Provider, DateTimeOffset StartedAt);
public sealed record AiRequestTrace(Guid Id, string Task, string Mode, DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt, string Status, AiRouteAttempt[] Attempts,
    DateTimeOffset? LastHeartbeatAt = null, DateTimeOffset? LeaseExpiresAt = null,
    AiPendingAttempt? PendingAttempt = null, DateTimeOffset? RecoveredAt = null);
public interface IRunningAiTraceStore
{
    Task<Stored<AiRequestTrace>[]> RunningAiTraces(CancellationToken ct);
}

public interface IAiRouter
{
    Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct);
}

// Identifies the successful attempt without storing credentials or endpoints.
public sealed record AiExecutionSource(Guid UsageId, string IntegrationId, string Model, string Provider,
    Guid? RequestId = null, int? TargetIndex = null, int? AttemptIndex = null);
public sealed record AiCompletion(string Text, AiExecutionSource Source);
public interface IProvenanceAiRouter
{
    Task<AiCompletion> CompleteWithProvenance(FactorySettings settings, string task, string instruction,
        string input, CancellationToken ct);
}

public sealed record AiToolDefinition(string Name, string Description, System.Text.Json.JsonElement Parameters);
public sealed record AiToolCall(string Id, string Name, string Arguments);
public sealed record AiChatMessage(string Role, string? Content, string? ToolCallId = null, AiToolCall[]? ToolCalls = null);
public sealed record AiToolReply(string? Content, AiToolCall[] ToolCalls);
public interface IToolAiRouter
{
    Task<AiToolReply> CompleteWithTools(FactorySettings settings, string task, AiChatMessage[] messages,
        AiToolDefinition[] tools, CancellationToken ct);
}

public interface ISettingsReplica
{
    Task Export(string provider, string target, FactorySettings settings, CancellationToken ct);
    Task<FactorySettings> Import(string provider, string target, CancellationToken ct);
}

public sealed record AiStreamPart(string? Text, AiToolReply? Reply = null);
public interface IStreamingToolAiRouter
{
    IAsyncEnumerable<AiStreamPart> StreamWithTools(FactorySettings settings, string task,
        AiChatMessage[] messages, AiToolDefinition[] tools, CancellationToken ct);
}
