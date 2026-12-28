namespace Factory.Domains;

public sealed record FeaturePlanItem(string Id, string Name, string[] DependsOn, string[] FlowIds);

public static class FeaturePlanner
{
    public static FeaturePlanItem[] Plan(Feature[] features)
    {
        var all = new List<Feature>();
        void Flatten(Feature f) { all.Add(f); foreach (var child in f.Children) Flatten(child); }
        foreach (var f in features) Flatten(f);
        var index = all.ToDictionary(f => f.Id, StringComparer.Ordinal);
        var states = new Dictionary<string, int>(StringComparer.Ordinal);
        var ordered = new List<Feature>();
        void Visit(Feature f)
        {
            if (states.TryGetValue(f.Id, out var state))
            {
                if (state == 1) throw new DomainException("Feature dependencies contain a cycle.");
                return;
            }
            states[f.Id] = 1;
            var dependencies = f.DependsOn ?? [];
            if (dependencies.Length != dependencies.Distinct(StringComparer.Ordinal).Count())
                throw new DomainException("Feature dependencies must be unique.");
            foreach (var dependency in dependencies)
            {
                if (dependency is null || !index.TryGetValue(dependency, out var parent))
                    throw new DomainException("A feature dependency does not exist.");
                Visit(parent);
            }
            states[f.Id] = 2;
            ordered.Add(f);
        }
        foreach (var f in all) Visit(f);
        var flows = all.SelectMany(f => f.Flows ?? []).ToArray();
        return ordered.Select(f => new FeaturePlanItem(f.Id, f.Name, f.DependsOn ?? [],
            flows.Where(flow => flow.FeatureIds.Contains(f.Id)).Select(flow => flow.Id).ToArray())).ToArray();
    }
}
