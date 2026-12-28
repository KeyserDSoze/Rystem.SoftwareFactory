using Factory.Domains;

namespace Factory.Business;

public static class EditorialVoting
{
    private static bool Valid(double n) => double.IsFinite(n) && n is >= 0 and <= 10;

    public static void Validate(double? score, Dictionary<string, double>? criteria, EditorialLineup lineup)
    {
        if (score.HasValue && !Valid(score.Value) || lineup.MinimumReviewerAverage.HasValue && !score.HasValue)
            throw new DomainException("A reviewer score between 0 and 10 is required.");
        foreach (var target in lineup.CriteriaTargets ?? new())
            if (criteria is null || !criteria.TryGetValue(target.Key, out var value) || !Valid(value))
                throw new DomainException("Every configured criterion needs a score between 0 and 10.");
    }

    public static bool Passes(EditorialReview[] reviews, EditorialLineup lineup)
    {
        if (lineup.MinimumReviewerAverage is double threshold)
        {
            if (reviews.Length == 0 || reviews.Any(r => !r.Score.HasValue || !Valid(r.Score.Value))) return false;
            if (reviews.Average(r => r.Score!.Value) < threshold ||
                reviews.Count(r => r.Score!.Value >= threshold) < lineup.MinimumReviewerVotes) return false;
        }
        foreach (var target in lineup.CriteriaTargets ?? new())
        {
            var values = new List<double>();
            foreach (var review in reviews)
            {
                if (review.Criteria is null || !review.Criteria.TryGetValue(target.Key, out var value) || !Valid(value)) return false;
                values.Add(value);
            }
            if (values.Count == 0 || values.Average() < target.Value) return false;
        }
        return true;
    }
}
