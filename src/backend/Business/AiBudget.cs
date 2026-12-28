namespace Factory.Business;

// Flows only through the current asynchronous work step.
public sealed record AiBudgetScope(Guid RunId, double MaxCostUsd);
public sealed record AiBudgetReservation(Guid Id, Guid RunId, double ReservedUsd, double? ActualUsd, DateTimeOffset At);
public interface IBudgetAwareAiRouter : IAiRouter { }

public static class AiBudgetContext
{
    private static readonly AsyncLocal<AiBudgetScope?> CurrentScope = new();
    public static AiBudgetScope? Current => CurrentScope.Value;
    public static IDisposable Enter(Guid runId, double? maxCostUsd)
    {
        var previous = CurrentScope.Value;
        CurrentScope.Value = maxCostUsd is double limit ? new(runId, limit) : null;
        return new Restore(() => CurrentScope.Value = previous);
    }
    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}

public sealed class AiBudgetLedger(IDocumentStore store)
{
    // A work-run lease serializes requests for a run. Unknown outcomes keep the reservation.
    public async Task<Stored<AiBudgetReservation>?> Reserve(AiBudgetScope scope, double amount, CancellationToken ct)
    {
        var entries = (await store.List<AiBudgetReservation>("ai-budget-reservation", ct))
            .Where(x => x.Value.RunId == scope.RunId);
        if (!double.IsFinite(amount) || amount < 0 ||
            entries.Sum(x => x.Value.ActualUsd ?? x.Value.ReservedUsd) + amount > scope.MaxCostUsd) return null;
        var entry = new AiBudgetReservation(Guid.NewGuid(), scope.RunId, amount, null, DateTimeOffset.UtcNow);
        return new(entry, await store.Save("ai-budget-reservation", entry.Id.ToString(), entry, 0, ct));
    }
    public async Task Complete(Stored<AiBudgetReservation> entry, double? actual)
    {
        if (actual is not double cost || !double.IsFinite(cost) || cost < 0) return;
        await store.Save("ai-budget-reservation", entry.Value.Id.ToString(), entry.Value with { ActualUsd = cost },
            entry.Revision, CancellationToken.None);
    }
    public async Task<AiBudgetReservation[]> History(Guid runId, CancellationToken ct) =>
        (await store.List<AiBudgetReservation>("ai-budget-reservation", ct)).Select(x => x.Value)
            .Where(x => x.RunId == runId).OrderBy(x => x.At).ToArray();
}
