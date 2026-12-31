using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Npgsql;
using Xunit;

namespace Factory.Tests;

// Local runs can opt in. CI sets REQUIRED so missing configuration fails the job.
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FACTORY_POSTGRES_TEST_CONNECTION")) &&
            Environment.GetEnvironmentVariable("FACTORY_POSTGRES_TEST_REQUIRED") != "1")
            Skip = "Set FACTORY_POSTGRES_TEST_CONNECTION to run against PostgreSQL.";
    }
}

public sealed class PostgresDocumentStoreTests
{
    private sealed class Database : IAsyncDisposable
    {
        private readonly NpgsqlDataSource admin;
        private readonly NpgsqlDataSource data;
        private readonly string schema;
        public PostgresDocumentStore Store { get; }

        private Database(NpgsqlDataSource admin, NpgsqlDataSource data, string schema)
        {
            this.admin = admin; this.data = data; this.schema = schema;
            Store = new(data);
        }

        public static async Task<Database> Create()
        {
            var connection = Environment.GetEnvironmentVariable("FACTORY_POSTGRES_TEST_CONNECTION");
            if (string.IsNullOrWhiteSpace(connection))
                throw new InvalidOperationException("The PostgreSQL test connection is required.");
            var schema = "factory_test_" + Guid.NewGuid().ToString("N");
            var admin = NpgsqlDataSource.Create(connection);
            try
            {
                await using var create = admin.CreateCommand($"""CREATE SCHEMA "{schema}" """);
                await create.ExecuteNonQueryAsync();
                var scoped = new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema };
                var db = new Database(admin, NpgsqlDataSource.Create(scoped.ConnectionString), schema);
                try { await db.Store.Initialize(default); return db; }
                catch { await db.DisposeAsync(); throw; }
            }
            catch { await admin.DisposeAsync(); throw; }
        }

        public async ValueTask DisposeAsync()
        {
            await data.DisposeAsync();
            try
            {
                await using var drop = admin.CreateCommand($"""DROP SCHEMA IF EXISTS "{schema}" CASCADE""");
                await drop.ExecuteNonQueryAsync();
            }
            finally { await admin.DisposeAsync(); }
        }
    }

    private sealed record Item(string Status);
    private sealed class Ai(params string[] replies) : IAiRouter
    {
        private int index;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct) =>
            Task.FromResult(replies[index++]);
    }

    [PostgresFact]
    public async Task AiHistoryPurgeChecksEligibilityAndCommitsReceiptAtomically()
    {
        await using var db = await Database.Create();
        var store = db.Store; var now = DateTimeOffset.UtcNow;
        var done = new AiRequestTrace(Guid.NewGuid(), "analysis", "text", now.AddDays(-101), now.AddDays(-100), "succeeded", []);
        var running = done with { Id = Guid.NewGuid(), Status = "running", FinishedAt = null };
        var usage = new AiUsage(Guid.NewGuid(), "analysis", "model", "model", "succeeded", now.AddDays(-100), 1, 1, 1, 1, null);
        var linked = usage with { Id = Guid.NewGuid(), RequestId = running.Id };
        foreach (var t in new[] { done, running }) await store.Save("ai-request-trace", t.Id.ToString(), t, 0, default);
        foreach (var u in new[] { usage, linked }) await store.Save("ai-usage", u.Id.ToString(), u, 0, default);
        var retention = new AiHistoryRetention(store);
        var preview = await retention.Preview(90, now, default);
        Assert.Equal(2, preview.Candidates.Length);
        await Assert.ThrowsAsync<ConcurrencyException>(() => retention.Purge(90,
            [new("trace", done.Id, 1), new("usage", usage.Id, 2)], AiHistoryRetention.Confirmation, now, default));
        Assert.NotNull(await store.Get<AiRequestTrace>("ai-request-trace", done.Id.ToString(), default));
        Assert.Empty(await store.List<AiHistoryPurgeReceipt>("ai-history-purge", default));
        await Assert.ThrowsAsync<Factory.Domains.DomainException>(() => retention.Purge(90,
            [new("usage", linked.Id, 1)], AiHistoryRetention.Confirmation, now, default));
        var receipt = await retention.Purge(90, [new("trace", done.Id, 1), new("usage", usage.Id, 1)],
            AiHistoryRetention.Confirmation, now, default);
        Assert.Null(await store.Get<AiRequestTrace>("ai-request-trace", done.Id.ToString(), default));
        Assert.NotNull(await store.Get<AiUsage>("ai-usage", linked.Id.ToString(), default));
        Assert.NotNull(await store.Get<AiHistoryPurgeReceipt>("ai-history-purge", receipt.Id.ToString(), default));
    }

    [PostgresFact]
    public async Task TraceRecoveryQueriesRunningDocumentsAndPreservesCompletedTraces()
    {
        await using var db = await Database.Create();
        var now = DateTimeOffset.UtcNow;
        var trace = new AiRequestTrace(Guid.NewGuid(), "analysis", "text", now.AddMinutes(-5), null, "running", [],
            now.AddMinutes(-4), now.AddMinutes(-2), new(Guid.NewGuid(), 0, 0, "primary", "model", "provider", now.AddMinutes(-4)));
        var done = trace with { Id = Guid.NewGuid(), Status = "succeeded", FinishedAt = now };
        await db.Store.Save("ai-request-trace", trace.Id.ToString(), trace, 0, default);
        await db.Store.Save("ai-request-trace", done.Id.ToString(), done, 0, default);
        Assert.Equal(trace.Id, Assert.Single(await db.Store.RunningAiTraces(default)).Value.Id);
        Assert.Equal(1, await AiTraceRecovery.Recover(db.Store, now, default));
        var recovered = (await db.Store.Get<AiRequestTrace>("ai-request-trace", trace.Id.ToString(), default))!.Value;
        Assert.Equal("interrupted", recovered.Status);
        Assert.Equal(trace.PendingAttempt, recovered.PendingAttempt);
        Assert.Empty(await db.Store.RunningAiTraces(default));
        Assert.Equal("succeeded", (await db.Store.Get<AiRequestTrace>("ai-request-trace", done.Id.ToString(), default))!.Value.Status);
    }

    [PostgresFact]
    public async Task TransactionRollsBackEarlierWritesOnAStaleRevision()
    {
        await using var db = await Database.Create();
        var store = db.Store;
        var a = await store.Save("threads", "a", new Item("open"), 0, default);
        var z = await store.Save("threads", "z", new Item("open"), 0, default);
        var proposal = await store.Save("proposals", "p", new Item("pending"), 0, default);

        // The first update executes before the stale second update inside the transaction.
        await Assert.ThrowsAsync<ConcurrencyException>(() => store.SaveMany<object>("threads", [
            new("a", new Item("handled"), a),
            new("p", new Item("applied"), proposal, "proposals"),
            new("z", new Item("handled"), z + 1)
        ], default));
        Assert.Equal(new Stored<Item>(new("open"), a), await store.Get<Item>("threads", "a", default));
        Assert.Equal(new Stored<Item>(new("pending"), proposal), await store.Get<Item>("proposals", "p", default));
        Assert.Equal(new Stored<Item>(new("open"), z), await store.Get<Item>("threads", "z", default));

        await store.SaveMany<object>("threads", [
            new("a", new Item("handled"), a), new("z", new Item("handled"), z),
            new("p", new Item("applied"), proposal, "proposals")
        ], default);
        Assert.Equal(new Stored<Item>(new("handled"), a + 1), await store.Get<Item>("threads", "a", default));
        Assert.Equal(new Stored<Item>(new("handled"), z + 1), await store.Get<Item>("threads", "z", default));
        Assert.Equal(new Stored<Item>(new("applied"), proposal + 1), await store.Get<Item>("proposals", "p", default));
    }

    [PostgresFact]
    public async Task BatchCreatesOnlyWhenAbsentAndRollsBackOnConflict()
    {
        await using var db = await Database.Create();
        var store = db.Store;
        await store.Save("proposals", "p", new Item("pending"), 0, default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => store.SaveMany<object>("preferences", [
            new("project", new Item("defaults"), 0),
            new("p", new Item("applied"), 2, "proposals")
        ], default));
        Assert.Null(await store.Get<Item>("preferences", "project", default));
        await store.SaveMany<object>("preferences", [
            new("project", new Item("defaults"), 0),
            new("p", new Item("applied"), 1, "proposals")
        ], default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => store.SaveMany<Item>("preferences", [
            new("project", new Item("other"), 0)
        ], default));
        Assert.Equal(new Stored<Item>(new("defaults"), 1), await store.Get<Item>("preferences", "project", default));
    }

    [PostgresFact]
    public async Task OverlappingTransactionsHaveOneWinnerAndNoPartialUpdates()
    {
        await using var db = await Database.Create();
        var store = db.Store;
        var a = await store.Save("threads", "a", new Item("open"), 0, default);
        var z = await store.Save("threads", "z", new Item("open"), 0, default);
        async Task<bool> Attempt(string status, bool reverse)
        {
            DocumentUpdate<Item>[] writes = [new("a", new(status), a), new("z", new(status), z)];
            if (reverse) Array.Reverse(writes);
            try { await store.SaveMany("threads", writes, default); return true; }
            catch (ConcurrencyException) { return false; }
        }
        var outcomes = await Task.WhenAll(Attempt("handled", false), Attempt("dismissed", true));
        Assert.Single(outcomes, x => x);
        var first = (await store.Get<Item>("threads", "a", default))!;
        var last = (await store.Get<Item>("threads", "z", default))!;
        Assert.Equal(first.Value.Status, last.Value.Status);
        Assert.Equal(a + 1, first.Revision);
        Assert.Equal(z + 1, last.Revision);
    }

    [PostgresFact]
    public async Task CopilotBatchAndUndoUseRealDocumentRevisions()
    {
        await using var db = await Database.Create();
        var store = db.Store;
        var ai = new Ai();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        project = await factory.Change(project.Value.Id, project.Revision, p => p with {
            Artifacts = [new("src/Stock.cs", "class Stock { }")] }, default);
        var annotations = new ArtifactAnnotations(store, factory);
        var first = await annotations.Create(project.Value.Id, project.Revision, "src/Stock.cs", 6, "Stock", "Check design", default, tag: "design");
        var second = await annotations.Create(project.Value.Id, project.Revision, "src/Stock.cs", 0, "class", "Check naming", default, tag: "design");
        var reply = System.Text.Json.JsonSerializer.Serialize(new { tool = "propose_annotation_statuses",
            args = new { status = "handled", from = "open", tag = "design", path = "", ids = Array.Empty<Guid>() } });
        var router = new Ai(reply);
        var queue = new VerificationQueue(store, factory);
        var copilot = new Copilot(store, factory, queue, new Autopilot(store, factory, queue), router);
        var turn = await copilot.Turn(new("project", project.Value.Id, null), null, "Handle design", default);
        var id = turn.Value.Messages.Last().ProposalId!.Value;
        var applied = await copilot.DecideAnnotation(id, false, false, default);
        Assert.Equal(2, applied.Changes!.Length);
        var changed = await annotations.Read(project.Value.Id, second.Value.Id, default);
        await annotations.Reply(project.Value.Id, second.Value.Id, changed.Revision, "Follow up", default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => copilot.DecideAnnotation(id, true, false, default));
        Assert.Equal("handled", (await annotations.Read(project.Value.Id, first.Value.Id, default)).Value.Status);
        Assert.Equal("applied", Assert.Single(await copilot.AnnotationProposals(project.Value.Id, default)).Status);
    }
}
