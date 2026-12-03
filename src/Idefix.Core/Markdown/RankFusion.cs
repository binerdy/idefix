namespace Idefix.Core.Markdown;

public static class RankFusion
{
    // 60 is the constant from the original reciprocal rank fusion paper; it keeps one list's top hit from dominating.
    private const double Damping = 60;

    public static IReadOnlyList<T> Fuse<T>(params IReadOnlyList<IReadOnlyList<T>> rankings)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(rankings);
        var scores = new Dictionary<T, double>();
        var firstSeen = new Dictionary<T, int>();
        foreach (var ranking in rankings)
        {
            for (var rank = 0; rank < ranking.Count; rank++)
            {
                var item = ranking[rank];
                scores[item] = scores.GetValueOrDefault(item) + (1 / (Damping + rank + 1));
                firstSeen.TryAdd(item, firstSeen.Count);
            }
        }

        return [.. scores.OrderByDescending(p => p.Value).ThenBy(p => firstSeen[p.Key]).Select(p => p.Key)];
    }

    public static double Cosine(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length != b.Length || a.Length == 0)
        {
            return 0;
        }

        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        return normA == 0 || normB == 0 ? 0 : dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }
}
