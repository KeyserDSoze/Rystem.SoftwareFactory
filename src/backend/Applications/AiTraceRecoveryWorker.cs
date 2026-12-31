using Factory.Business;
using Factory.Infrastructures;

namespace Factory.Applications;

public sealed class AiTraceRecoveryWorker(IDocumentStore store, ILogger<AiTraceRecoveryWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var count = await AiTraceRecovery.Recover(store, DateTimeOffset.UtcNow, stoppingToken);
                if (count > 0) log.LogInformation("Recovered {Count} interrupted AI request traces", count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { log.LogWarning("AI trace recovery failed with {Type}", ex.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
