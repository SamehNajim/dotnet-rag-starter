namespace RagStarter;

public static class ReciprocalRankFusion
{
    /// <summary>
    /// Scores each ID as the sum of 1 / (k + rank) over the rankings that contain it, with ranks starting at 1.
    /// Only positions are used, so the rankings may have unrelated score scales.
    /// </summary>
    public static IReadOnlyList<(string Id, double Score)> Fuse(int k, params IReadOnlyList<string>[] rankings)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(k);
        ArgumentNullException.ThrowIfNull(rankings);

        var scores = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var ranking in rankings)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < ranking.Count; i++)
            {
                if (seen.Add(ranking[i]))
                {
                    scores[ranking[i]] = scores.GetValueOrDefault(ranking[i]) + (1.0 / (k + i + 1));
                }
            }
        }

        // The ID tie-break makes results repeatable: rank 1 in one list ties with rank 1 in the other.
        return [.. scores
            .OrderByDescending(s => s.Value)
            .ThenBy(s => s.Key, StringComparer.Ordinal)
            .Select(s => (s.Key, s.Value))];
    }
}
