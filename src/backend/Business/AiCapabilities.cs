using Factory.Domains;

namespace Factory.Business;

public sealed record AiCapabilitySnapshot(string IntegrationId, string Model, DateTimeOffset At, string Metadata,
    int? ContextTokens, int? OutputTokens, string Tools, string? Fingerprint = null);
public interface IAiCapabilityProbe
{
    Task<AiCapabilitySnapshot> Probe(FactorySettings settings, string integrationId, bool testTools, CancellationToken ct);
}

public static class AiTokenEstimate
{
    // Calibrate the character heuristic using recent provider-reported input usage.
    // Keep the original estimate in usage records so calibration does not compound.
    public static int Calibrate(int estimate, IEnumerable<AiUsage> history, string integrationId, string model,
        string estimateMethod = "characters")
    {
        var ratios = history.Where(x => x.IntegrationId == integrationId && x.Model == model &&
                x.Status == "succeeded" && x.Task != "embedding" && x.InputTokens is > 0 && x.EstimatedInputTokens > 0 &&
                (x.EstimateMethod ?? "characters") == estimateMethod)
            .OrderByDescending(x => x.At).Take(20)
            .Select(x => (double)x.InputTokens!.Value / x.EstimatedInputTokens).ToArray();
        if (ratios.Length < 3) return estimate;
        double factor = Math.Clamp(ratios.Max(), 1, 4);
        return (int)Math.Min(int.MaxValue, Math.Ceiling(estimate * factor));
    }
}
