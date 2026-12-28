namespace Factory.Business;

public sealed record TextMerge(string? Content, bool Conflict);

public static class ThreeWayText
{
    private sealed record Edit(int Start, int End, string[] Lines);

    // Bound the quadratic LCS table. Large divergent files require manual resolution.
    private static List<Edit>? Diff(string[] basis, string[] changed)
    {
        if ((long)(basis.Length + 1) * (changed.Length + 1) > 2_000_000) return null;
        var lcs = new int[basis.Length + 1, changed.Length + 1];
        for (int i = basis.Length - 1; i >= 0; i--)
            for (int j = changed.Length - 1; j >= 0; j--)
                lcs[i, j] = basis[i] == changed[j] ? 1 + lcs[i + 1, j + 1] : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
        var edits = new List<Edit>();
        int a = 0, b = 0;
        while (a < basis.Length || b < changed.Length)
        {
            if (a < basis.Length && b < changed.Length && basis[a] == changed[b]) { a++; b++; continue; }
            int start = a;
            var lines = new List<string>();
            while (a < basis.Length || b < changed.Length)
            {
                if (a < basis.Length && b < changed.Length && basis[a] == changed[b]) break;
                if (b < changed.Length && (a == basis.Length || lcs[a, b + 1] >= lcs[a + 1, b])) lines.Add(changed[b++]);
                else a++;
            }
            edits.Add(new(start, a, [.. lines]));
        }
        return edits;
    }

    private static bool Same(Edit a, Edit b) => a.Start == b.Start && a.End == b.End && a.Lines.SequenceEqual(b.Lines);
    private static bool Overlap(Edit a, Edit b)
    {
        if (a.Start == a.End) return a.Start >= b.Start && a.Start <= b.End;
        if (b.Start == b.End) return b.Start >= a.Start && b.Start <= a.End;
        return a.Start < b.End && b.Start < a.End;
    }

    public static TextMerge Merge(string? basis, string? ours, string? theirs)
    {
        if (ours == theirs || theirs == basis) return new(ours, false);
        if (ours == basis) return new(theirs, false);
        if (basis is null || ours is null || theirs is null) return new(null, true);
        var original = basis.Split('\n');
        var left = Diff(original, ours.Split('\n'));
        var right = Diff(original, theirs.Split('\n'));
        if (left is null || right is null) return new(null, true);
        var edits = new List<Edit>(left);
        foreach (var edit in right)
        {
            if (left.Any(e => Same(e, edit))) continue;
            if (left.Any(e => Overlap(e, edit))) return new(null, true);
            edits.Add(edit);
        }
        var result = new List<string>();
        var position = 0;
        foreach (var edit in edits.OrderBy(e => e.Start).ThenBy(e => e.End))
        {
            result.AddRange(original[position..edit.Start]);
            result.AddRange(edit.Lines);
            position = edit.End;
        }
        result.AddRange(original[position..]);
        return new(string.Join('\n', result), false);
    }
}
