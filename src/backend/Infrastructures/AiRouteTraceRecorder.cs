using Factory.Business;
using Microsoft.Extensions.Logging;

namespace Factory.Infrastructures;

// Each logical request owns one revisioned recorder. No prompts or credentials are stored.
internal sealed class AiRouteTraceRecorder(IDocumentStore store, ILogger log, string task, string mode)
{
    internal static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(20);
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly CancellationTokenSource stop = new();
    private AiRequestTrace trace = new(Guid.NewGuid(), task, mode, DateTimeOffset.UtcNow, null, "running", []);
    private long revision;
    private bool available = true;
    private bool ownershipLost;
    private Task heartbeat = Task.CompletedTask;
    public Guid Id => trace.Id;
    public int AttemptCount => trace.Attempts.Length;

    // Called with the gate held. A stale revision must never overwrite a recovered trace.
    private async Task Save()
    {
        if (!available) return;
        try
        {
            if (trace.Status == "running")
            {
                var now = DateTimeOffset.UtcNow;
                trace = trace with { LastHeartbeatAt = now, LeaseExpiresAt = now + LeaseDuration };
            }
            revision = await store.Save("ai-request-trace", trace.Id.ToString(), trace, revision, CancellationToken.None);
        }
        catch (Exception ex)
        {
            available = false;
            ownershipLost = ex is ConcurrencyException;
            log.LogWarning("AI request trace could not be saved ({Type})", ex.GetType().Name);
        }
    }

    private async Task Heartbeat()
    {
        try
        {
            while (true)
            {
                await Task.Delay(HeartbeatInterval, stop.Token);
                await gate.WaitAsync(stop.Token);
                try { await Save(); if (!available) return; }
                finally { gate.Release(); }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }

    public async Task Start()
    {
        await gate.WaitAsync();
        try { await Save(); }
        finally { gate.Release(); }
        if (available) heartbeat = Heartbeat();
    }

    public async Task BeginAttempt(AiPendingAttempt attempt)
    {
        await gate.WaitAsync();
        try
        {
            if (ownershipLost) throw new ExternalServiceException("AI trace ownership expired before dispatch.");
            trace = trace with { PendingAttempt = attempt };
            await Save();
            if (ownershipLost) throw new ExternalServiceException("AI trace ownership expired before dispatch.");
        }
        finally { gate.Release(); }
    }

    public async Task Attempt(AiRouteAttempt attempt)
    {
        await gate.WaitAsync();
        try
        {
            trace = trace with { Attempts = [.. trace.Attempts, attempt], PendingAttempt = null };
            await Save();
        }
        finally { gate.Release(); }
    }

    public async Task Finish(string status)
    {
        stop.Cancel();
        await heartbeat;
        await gate.WaitAsync();
        try
        {
            trace = trace with { Status = status, FinishedAt = DateTimeOffset.UtcNow, LeaseExpiresAt = null };
            await Save();
        }
        finally { gate.Release(); stop.Dispose(); }
    }
}

public static class AiTraceRecovery
{
    // Allow a short clock-skew margin between API replicas. Legacy traces have no lease
    // and cannot safely be classified as abandoned.
    public static readonly TimeSpan ClockSkewAllowance = TimeSpan.FromSeconds(30);

    public static async Task<int> Recover(IDocumentStore store, DateTimeOffset now, CancellationToken ct)
    {
        int recovered = 0;
        var running = store is IRunningAiTraceStore indexed
            ? await indexed.RunningAiTraces(ct)
            : await store.List<AiRequestTrace>("ai-request-trace", ct);
        foreach (var item in running)
        {
            ct.ThrowIfCancellationRequested();
            var trace = item.Value;
            if (trace.Status != "running" || trace.LeaseExpiresAt is not { } expires || expires + ClockSkewAllowance > now)
                continue;
            try
            {
                // The provider outcome and the actual finish time are unknown.
                await store.Save("ai-request-trace", trace.Id.ToString(),
                    trace with { Status = "interrupted", LeaseExpiresAt = null, RecoveredAt = now }, item.Revision, ct);
                recovered++;
            }
            catch (ConcurrencyException) { /* Another replica renewed or completed the trace. */ }
        }
        return recovered;
    }
}
