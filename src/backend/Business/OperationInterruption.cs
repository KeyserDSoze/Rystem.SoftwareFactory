namespace Factory.Business;

// Watch durable state so a stop issued on another API instance also reaches
// the provider token. A failed state check stops the operation conservatively.
internal sealed class OperationInterruption : IAsyncDisposable
{
    private readonly CancellationTokenSource shutdown = new();
    private readonly CancellationTokenSource linked;
    private readonly Task monitor;
    public CancellationToken Token => linked.Token;

    public OperationInterruption(CancellationToken parent, Func<CancellationToken, Task<bool>> shouldStop)
    {
        linked = CancellationTokenSource.CreateLinkedTokenSource(parent, shutdown.Token);
        monitor = Watch(shouldStop);
    }

    private async Task Watch(Func<CancellationToken, Task<bool>> shouldStop)
    {
        try
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), shutdown.Token);
                if (await shouldStop(shutdown.Token)) { linked.Cancel(); return; }
            }
        }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
        catch (Exception) { linked.Cancel(); }
    }

    public async ValueTask DisposeAsync()
    {
        shutdown.Cancel();
        await monitor;
        linked.Dispose();
        shutdown.Dispose();
    }
}
