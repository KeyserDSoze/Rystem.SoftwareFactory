using Factory.Business;
using Npgsql;
using System.Text.Json;

namespace Factory.Infrastructures;

public sealed class MemoryDocumentStore : IDocumentStore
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
                updates.Any(u => u.Revision <= 0 || !documents.TryGetValue((u.Kind ?? kind, u.Id), out var entry) || entry.Revision != u.Revision))
                throw new ConcurrencyException();
            var serialized = updates.Select(u => (Kind: u.Kind ?? kind, u.Id, Json: JsonSerializer.Serialize(u.Value, Json), Revision: checked(u.Revision + 1))).ToArray();
            foreach (var u in serialized) documents[(u.Kind, u.Id)] = (u.Json, u.Revision);
        }
        return Task.CompletedTask;
    }

}

public sealed class PostgresDocumentStore(NpgsqlDataSource dataSource) : IDocumentStore, IRunningAiTraceStore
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
        if (updates.Select(u => (u.Kind ?? kind, u.Id)).Distinct().Count() != updates.Length || updates.Any(u => u.Revision <= 0))
            throw new ConcurrencyException();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        // Consistent lock order prevents two overlapping batches from deadlocking.
        foreach (var u in updates.OrderBy(u => u.Kind ?? kind, StringComparer.Ordinal).ThenBy(u => u.Id, StringComparer.Ordinal))
        {
            await using var cmd = new NpgsqlCommand(
                "UPDATE factory_documents SET payload=CAST(@payload AS jsonb), revision=revision+1 WHERE kind=@kind AND id=@id AND revision=@revision",
                connection, transaction);
            cmd.Parameters.AddWithValue("kind", u.Kind ?? kind);
            cmd.Parameters.AddWithValue("id", u.Id);
            cmd.Parameters.AddWithValue("payload", JsonSerializer.Serialize(u.Value, Json));
            cmd.Parameters.AddWithValue("revision", u.Revision);
            if (await cmd.ExecuteNonQueryAsync(ct) != 1) throw new ConcurrencyException();
        }
        await transaction.CommitAsync(ct);
    }

}
