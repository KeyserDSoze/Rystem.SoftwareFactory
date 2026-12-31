using Factory.Business;
using Microsoft.Extensions.Logging;

namespace Factory.Infrastructures;

// Each logical request owns one recorder. No prompt, endpoint or credential is stored.
internal sealed class AiRouteTraceRecorder(IDocumentStore store, ILogger log, string task, string mode)
{
    private AiRequestTrace trace = new(Guid.NewGuid(), task, mode, DateTimeOffset.UtcNow, null, "running", []);
    private long revision;
    private bool available = true;
    public Guid Id => trace.Id;
    public int AttemptCount => trace.Attempts.Length;

    private async Task Save()
    {
        if (!available) return;
        try { revision = await store.Save("ai-request-trace", trace.Id.ToString(), trace, revision, CancellationToken.None); }
        catch (Exception ex)
        {
            available = false;
            log.LogWarning("AI request trace could not be saved ({Type})", ex.GetType().Name);
        }
    }

    public Task Start() => Save();
    public Task Attempt(AiRouteAttempt attempt)
    {
        trace = trace with { Attempts = [.. trace.Attempts, attempt] };
        return Save();
    }
    public Task Finish(string status)
    {
        trace = trace with { Status = status, FinishedAt = DateTimeOffset.UtcNow };
        return Save();
    }
}
