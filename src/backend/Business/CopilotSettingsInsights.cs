using Factory.Domains;
using System.Text.Json;

namespace Factory.Business;

// Only explicitly selected fields may cross the Copilot boundary.
public sealed class CopilotSettingsInsights(IDocumentStore store)
{
    public static object Settings(Stored<FactorySettings> stored)
    {
        var s = stored.Value;
        var knownTools = Copilot.Tools.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        return new
        {
            stored.Revision, s.Language, integrationCount = s.Integrations.Length,
            configuredRouteCount = s.Routes.Count(r => r.Value.Length > 0),
            roleCount = s.Roles.Length, squadCount = s.Squads?.Length ?? 0,
            presetCount = s.ProjectTeamPresets?.Length ?? 0,
            disabledTools = (s.CopilotDisabledTools ?? []).Where(knownTools.Contains).Order(StringComparer.Ordinal),
            s.UseSemanticContext, embeddingConfigured = s.EmbeddingIntegrationId is not null
        };
    }

    private sealed record UsageQuery(string Period, string GroupBy, string? Task, string? IntegrationId, int Offset, int Limit);
    private sealed record Totals(int Attempts, long ReportedInputTokens, long ReportedOutputTokens,
        int UnknownTokenAttempts, double? EstimatedCostUsd, int UnpricedAttempts);

    private static UsageQuery Query(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object ||
            args.EnumerateObject().Any(p => p.Name is not ("period" or "groupBy" or "task" or "integrationId" or "offset" or "limit")) ||
            args.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != args.EnumerateObject().Count())
            throw new DomainException("Invalid usage insights arguments.");
        string? Text(string name)
        {
            if (!args.TryGetProperty(name, out var value)) return null;
            if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()) || value.GetString()!.Length > 200)
                throw new DomainException("Invalid usage insights " + name + ".");
            return value.GetString();
        }
        int Number(string name, int fallback, int min, int max)
        {
            if (!args.TryGetProperty(name, out var value)) return fallback;
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int n) || n < min || n > max)
                throw new DomainException("Invalid usage insights " + name + ".");
            return n;
        }
        var period = Text("period") ?? "month";
        var group = Text("groupBy") ?? "task";
        if (period is not ("month" or "all") || group is not ("task" or "model" or "day"))
            throw new DomainException("Invalid usage insights period or grouping.");
        return new(period, group, Text("task"), Text("integrationId"),
            Number("offset", 0, 0, int.MaxValue), Number("limit", 20, 1, 50));
    }

    private static Totals Summarize(AiUsage[] rows)
    {
        var priced = rows.Where(r => r.EstimatedCostUsd.HasValue).ToArray();
        return new(rows.Length, rows.Sum(r => (long)(r.InputTokens ?? 0)), rows.Sum(r => (long)(r.OutputTokens ?? 0)),
            rows.Count(r => r.InputTokens is null || r.OutputTokens is null && r.Mode != "embedding" && r.Task != "embedding"),
            priced.Length == 0 ? null : priced.Sum(r => r.EstimatedCostUsd!.Value), rows.Length - priced.Length);
    }

    public async Task<object> Usage(JsonElement args, DateTimeOffset now, CancellationToken ct)
    {
        var query = Query(args);
        var utc = now.ToUniversalTime();
        var rows = (await store.List<AiUsage>("ai-usage", ct)).Select(s => s.Value)
            .Where(r => (query.Period == "all" || r.At.UtcDateTime.Year == utc.Year && r.At.UtcDateTime.Month == utc.Month) &&
                (query.Task is null || r.Task == query.Task) &&
                (query.IntegrationId is null || r.IntegrationId == query.IntegrationId)).ToArray();
        var groups = rows.GroupBy(r => query.GroupBy switch
        {
            "model" => (Key: r.Model, IntegrationId: (string?)r.IntegrationId),
            "day" => (Key: r.At.UtcDateTime.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), IntegrationId: (string?)null),
            _ => (Key: r.Task, IntegrationId: (string?)null)
        }).OrderBy(g => g.Key.Key, StringComparer.Ordinal).ThenBy(g => g.Key.IntegrationId, StringComparer.Ordinal)
          .Select(g => new { g.Key.Key, g.Key.IntegrationId, totals = Summarize(g.ToArray()) }).ToArray();
        return new
        {
            query.Period, query.GroupBy, total = Summarize(rows), totalGroups = groups.Length,
            groups = groups.Skip(query.Offset).Take(query.Limit),
            nextOffset = query.Offset < groups.Length - query.Limit ? query.Offset + query.Limit : (int?)null,
            basis = "Retained attempts, UTC. Costs are estimates; missing token counts and costs are unknown."
        };
    }
}
