using Factory.Business;
using Npgsql;
using System.Text.Json;

namespace Factory.Infrastructures;

internal static class AiHistoryDocuments
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    internal static AiHistoryCandidate? Read(string kind, string id, string payload, long revision)
    {
        if (!Guid.TryParseExact(id, "D", out var key)) return null;
        try
        {
            var candidate = kind switch
            {
                "ai-request-trace" => JsonSerializer.Deserialize<AiRequestTrace>(payload, Json) is { } trace
                    ? AiHistoryRetention.Candidate(new Stored<AiRequestTrace>(trace, revision)) : null,
                "ai-usage" => JsonSerializer.Deserialize<AiUsage>(payload, Json) is { } usage
                    ? AiHistoryRetention.Candidate(new Stored<AiUsage>(usage, revision)) : null,
                _ => null
            };
            return candidate?.Id == key ? candidate : null;
        }
        catch (JsonException) { return null; }
    }

    internal static string Kind(string kind) => kind switch
    {
        "trace" => "ai-request-trace", "usage" => "ai-usage",
        _ => throw new Factory.Domains.DomainException("Invalid AI history kind.")
    };

    internal static Guid? LinkedRequest(string payload)
    {
        try { return JsonSerializer.Deserialize<AiUsage>(payload, Json)?.RequestId; }
        catch (JsonException) { return null; }
    }

    internal static bool Running(string payload)
    {
        try { return JsonSerializer.Deserialize<AiRequestTrace>(payload, Json)?.Status == "running"; }
        catch (JsonException) { return true; }
    }

    internal static void Verify(AiHistorySelection selection, AiHistoryCandidate? candidate, DateTimeOffset cutoff)
    {
        if (candidate is null)
            throw new Factory.Domains.DomainException("The selected history record is not eligible.");
        if (candidate.Revision != selection.Revision) throw new ConcurrencyException();
        if (candidate.Kind != selection.Kind || candidate.At >= cutoff)
            throw new Factory.Domains.DomainException("The selected history record is not eligible.");
    }
}

public sealed class MemoryDocumentStore : IDocumentStore, IAiHistoryStore
{
    private readonly Dictionary<(string, string), (string Json, long Revision)> documents = [];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public Task<Stored<T>?> Get<T>(string kind, string id, CancellationToken ct)
    {
        lock (documents)
        {
            if (!documents.TryGetValue((kind, id), out var entry)) return Task.FromResult<Stored<T>?>(null);
            return Task.FromResult<Stored<T>?>(new(JsonSerializer.Deserialize<T>(entry.Json, Json)!, entry.Revision));
        }
    }
    public Task<Stored<T>[]> List<T>(string kind, CancellationToken ct)
    {
        lock (documents)
            return Task.FromResult(documents.Where(d => d.Key.Item1 == kind)
                .Select(d => new Stored<T>(JsonSerializer.Deserialize<T>(d.Value.Json, Json)!, d.Value.Revision)).ToArray());
    }
    public Task<long> Save<T>(string kind, string id, T value, long expectedRevision, CancellationToken ct)
    {
        lock (documents)
        {
            var revision = documents.TryGetValue((kind, id), out var entry) ? entry.Revision : 0;
            if (revision != expectedRevision) throw new ConcurrencyException();
            var next = revision + 1;
            documents[(kind, id)] = (JsonSerializer.Serialize(value, Json), next);
            return Task.FromResult(next);
        }
    }
    public Task SaveMany<T>(string kind, DocumentUpdate<T>[] updates, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (documents)
        {
            if (updates.Select(u => (u.Kind ?? kind, u.Id)).Distinct().Count() != updates.Length ||
                updates.Any(u => u.Revision < 0 ||
                    (documents.TryGetValue((u.Kind ?? kind, u.Id), out var entry) ? entry.Revision : 0) != u.Revision))
                throw new ConcurrencyException();
            var serialized = updates.Select(u => (Kind: u.Kind ?? kind, u.Id, Json: JsonSerializer.Serialize(u.Value, Json), Revision: checked(u.Revision + 1))).ToArray();
            foreach (var u in serialized) documents[(u.Kind, u.Id)] = (u.Json, u.Revision);
        }
        return Task.CompletedTask;
    }

    public Task<AiHistoryCandidate[]> AiHistoryCandidates(DateTimeOffset cutoff, int limit, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (documents)
            return Task.FromResult(documents.Where(d => d.Key.Item1 is "ai-request-trace" or "ai-usage")
                .Where(d => d.Key.Item1 != "ai-usage" || !HasRunningRequest(d.Value.Json))
                .Select(d => AiHistoryDocuments.Read(d.Key.Item1, d.Key.Item2, d.Value.Json, d.Value.Revision))
                .OfType<AiHistoryCandidate>().Where(c => c.At < cutoff).OrderBy(c => c.At)
                .ThenBy(c => c.Kind, StringComparer.Ordinal).ThenBy(c => c.Id).Take(limit).ToArray());
    }

    private bool HasRunningRequest(string payload) =>
        AiHistoryDocuments.LinkedRequest(payload) is Guid id &&
        documents.TryGetValue(("ai-request-trace", id.ToString()), out var trace) && AiHistoryDocuments.Running(trace.Json);

    public Task PurgeAiHistory(AiHistoryPurgeReceipt receipt, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (documents)
        {
            foreach (var selection in receipt.Deleted)
            {
                var kind = AiHistoryDocuments.Kind(selection.Kind);
                var id = selection.Id.ToString();
                if (!documents.TryGetValue((kind, id), out var entry)) throw new ConcurrencyException();
                if (entry.Revision != selection.Revision) throw new ConcurrencyException();
                if (selection.Kind == "usage" && HasRunningRequest(entry.Json))
                    throw new Factory.Domains.DomainException("The selected usage belongs to an active request.");
                AiHistoryDocuments.Verify(selection, AiHistoryDocuments.Read(kind, id, entry.Json, entry.Revision), receipt.Cutoff);
            }
            var receiptKey = ("ai-history-purge", receipt.Id.ToString());
            if (documents.ContainsKey(receiptKey)) throw new ConcurrencyException();
            var json = JsonSerializer.Serialize(receipt, Json);
            foreach (var selection in receipt.Deleted)
                documents.Remove((AiHistoryDocuments.Kind(selection.Kind), selection.Id.ToString()));
            documents[receiptKey] = (json, 1);
        }
        return Task.CompletedTask;
    }

}

public sealed class PostgresDocumentStore(NpgsqlDataSource dataSource) : IDocumentStore, IRunningAiTraceStore, IAiHistoryStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task Initialize(CancellationToken ct)
    {
        await using var cmd = dataSource.CreateCommand("""
            CREATE TABLE IF NOT EXISTS factory_documents (
                kind text NOT NULL, id text NOT NULL, revision bigint NOT NULL,
                payload jsonb NOT NULL, PRIMARY KEY (kind, id)
            );
            CREATE INDEX IF NOT EXISTS factory_running_ai_traces ON factory_documents (id)
                WHERE kind = 'ai-request-trace' AND payload->>'status' = 'running'
            """);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<Stored<T>?> Get<T>(string kind, string id, CancellationToken ct)
    {
        await using var cmd = dataSource.CreateCommand(
            "SELECT payload::text, revision FROM factory_documents WHERE kind = @kind AND id = @id");
        cmd.Parameters.AddWithValue("kind", kind);
        cmd.Parameters.AddWithValue("id", id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(JsonSerializer.Deserialize<T>(reader.GetString(0), Json)!, reader.GetInt64(1)) : null;
    }

    public async Task<Stored<T>[]> List<T>(string kind, CancellationToken ct)
    {
        await using var cmd = dataSource.CreateCommand(
            "SELECT payload::text, revision FROM factory_documents WHERE kind = @kind ORDER BY id");
        cmd.Parameters.AddWithValue("kind", kind);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        List<Stored<T>> result = [];
        while (await reader.ReadAsync(ct))
            result.Add(new(JsonSerializer.Deserialize<T>(reader.GetString(0), Json)!, reader.GetInt64(1)));
        return [.. result];
    }

    public async Task<Stored<AiRequestTrace>[]> RunningAiTraces(CancellationToken ct)
    {
        await using var cmd = dataSource.CreateCommand("""
            SELECT payload::text, revision FROM factory_documents
            WHERE kind = 'ai-request-trace' AND payload->>'status' = 'running'
            """);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        List<Stored<AiRequestTrace>> result = [];
        while (await reader.ReadAsync(ct))
            result.Add(new(JsonSerializer.Deserialize<AiRequestTrace>(reader.GetString(0), Json)!, reader.GetInt64(1)));
        return [.. result];
    }

    public async Task<AiHistoryCandidate[]> AiHistoryCandidates(DateTimeOffset cutoff, int limit, CancellationToken ct)
    {
        await using var cmd = dataSource.CreateCommand("""
            WITH history AS (
                SELECT kind, id, revision, payload,
                    CASE WHEN kind = 'ai-usage' AND (payload->>'status' IN
                            ('succeeded','failed','cancelled','incomplete','provider-error','invalid-response',
                             'configuration','context-limit','budget-configuration','budget-limit')
                            OR payload->>'status' ~ '^http-[0-9]{3}$') THEN (payload->>'at')::timestamptz
                         WHEN kind = 'ai-request-trace' AND payload->>'status' IN
                            ('succeeded','failed','cancelled','incomplete','interrupted')
                         THEN COALESCE((payload->>'finishedAt')::timestamptz,
                             CASE WHEN payload->>'status' = 'interrupted' THEN (payload->>'recoveredAt')::timestamptz END)
                    END AS completed
                FROM factory_documents WHERE kind IN ('ai-usage','ai-request-trace')
            )
            SELECT h.kind, h.id, h.payload::text, h.revision FROM history h
            WHERE completed < @cutoff AND (h.kind <> 'ai-usage' OR NOT EXISTS (
                SELECT 1 FROM factory_documents t WHERE t.kind = 'ai-request-trace'
                    AND t.id = h.payload->>'requestId' AND t.payload->>'status' = 'running'))
            ORDER BY completed, h.kind, h.id LIMIT @limit
            """);
        cmd.Parameters.AddWithValue("cutoff", cutoff.UtcDateTime);
        cmd.Parameters.AddWithValue("limit", Math.Clamp(limit, 1, AiHistoryRetention.BatchLimit));
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        List<AiHistoryCandidate> result = [];
        while (await reader.ReadAsync(ct))
            if (AiHistoryDocuments.Read(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3)) is { } candidate &&
                candidate.At < cutoff) result.Add(candidate);
        return [.. result];
    }

    public async Task PurgeAiHistory(AiHistoryPurgeReceipt receipt, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        // Lock in a consistent order, then validate the exact revisions before deleting anything.
        foreach (var selection in receipt.Deleted.OrderBy(s => s.Kind, StringComparer.Ordinal).ThenBy(s => s.Id))
        {
            var kind = AiHistoryDocuments.Kind(selection.Kind);
            await using var read = new NpgsqlCommand(
                "SELECT payload::text, revision FROM factory_documents WHERE kind=@kind AND id=@id FOR UPDATE", connection, transaction);
            read.Parameters.AddWithValue("kind", kind);
            read.Parameters.AddWithValue("id", selection.Id.ToString());
            await using var reader = await read.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) throw new ConcurrencyException();
            var revision = reader.GetInt64(1);
            if (revision != selection.Revision) throw new ConcurrencyException();
            var payload = reader.GetString(0);
            AiHistoryDocuments.Verify(selection, AiHistoryDocuments.Read(kind, selection.Id.ToString(), payload, revision), receipt.Cutoff);
            // Dispose the reader before issuing another command on this connection.
            await reader.DisposeAsync();
            if (selection.Kind == "usage" && AiHistoryDocuments.LinkedRequest(payload) is Guid requestId)
            {
                await using var linked = new NpgsqlCommand(
                    "SELECT payload::text FROM factory_documents WHERE kind='ai-request-trace' AND id=@id FOR SHARE", connection, transaction);
                linked.Parameters.AddWithValue("id", requestId.ToString());
                if (await linked.ExecuteScalarAsync(ct) is string trace && AiHistoryDocuments.Running(trace))
                    throw new Factory.Domains.DomainException("The selected usage belongs to an active request.");
            }
        }
        foreach (var selection in receipt.Deleted)
        {
            await using var delete = new NpgsqlCommand(
                "DELETE FROM factory_documents WHERE kind=@kind AND id=@id AND revision=@revision", connection, transaction);
            delete.Parameters.AddWithValue("kind", AiHistoryDocuments.Kind(selection.Kind));
            delete.Parameters.AddWithValue("id", selection.Id.ToString());
            delete.Parameters.AddWithValue("revision", selection.Revision);
            if (await delete.ExecuteNonQueryAsync(ct) != 1) throw new ConcurrencyException();
        }
        await using (var audit = new NpgsqlCommand(
            "INSERT INTO factory_documents(kind,id,revision,payload) VALUES ('ai-history-purge',@id,1,CAST(@payload AS jsonb))", connection, transaction))
        {
            audit.Parameters.AddWithValue("id", receipt.Id.ToString());
            audit.Parameters.AddWithValue("payload", JsonSerializer.Serialize(receipt, Json));
            await audit.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    public async Task<long> Save<T>(string kind, string id, T value, long expectedRevision, CancellationToken ct)
    {
        var sql = expectedRevision == 0
            ? "INSERT INTO factory_documents(kind,id,revision,payload) VALUES (@kind,@id,1,CAST(@payload AS jsonb)) ON CONFLICT DO NOTHING"
            : "UPDATE factory_documents SET payload=CAST(@payload AS jsonb), revision=revision+1 WHERE kind=@kind AND id=@id AND revision=@revision";
        await using var cmd = dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("kind", kind);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("payload", JsonSerializer.Serialize(value, Json));
        if (expectedRevision != 0) cmd.Parameters.AddWithValue("revision", expectedRevision);
        if (await cmd.ExecuteNonQueryAsync(ct) != 1) throw new ConcurrencyException();
        return expectedRevision + 1;
    }
    public async Task SaveMany<T>(string kind, DocumentUpdate<T>[] updates, CancellationToken ct)
    {
        if (updates.Select(u => (u.Kind ?? kind, u.Id)).Distinct().Count() != updates.Length || updates.Any(u => u.Revision < 0))
            throw new ConcurrencyException();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        // Consistent lock order prevents two overlapping batches from deadlocking.
        foreach (var u in updates.OrderBy(u => u.Kind ?? kind, StringComparer.Ordinal).ThenBy(u => u.Id, StringComparer.Ordinal))
        {
            var sql = u.Revision == 0
                ? "INSERT INTO factory_documents(kind,id,revision,payload) VALUES (@kind,@id,1,CAST(@payload AS jsonb)) ON CONFLICT DO NOTHING"
                : "UPDATE factory_documents SET payload=CAST(@payload AS jsonb), revision=revision+1 WHERE kind=@kind AND id=@id AND revision=@revision";
            await using var cmd = new NpgsqlCommand(sql, connection, transaction);
            cmd.Parameters.AddWithValue("kind", u.Kind ?? kind);
            cmd.Parameters.AddWithValue("id", u.Id);
            cmd.Parameters.AddWithValue("payload", JsonSerializer.Serialize(u.Value, Json));
            if (u.Revision != 0) cmd.Parameters.AddWithValue("revision", u.Revision);
            if (await cmd.ExecuteNonQueryAsync(ct) != 1) throw new ConcurrencyException();
        }
        await transaction.CommitAsync(ct);
    }

}
