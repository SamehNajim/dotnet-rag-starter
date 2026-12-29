namespace RagStarter.Eval;

/// <summary>Ranking metrics with binary relevance. Rankings must not contain duplicates.</summary>
public static class RankingMetrics
{
    /// <summary>Share of the relevant items that appear in the first <paramref name="k"/> results.</summary>
    public static double RecallAt(int k, IReadOnlyList<string> ranking, IReadOnlySet<string> relevant)
    {
        Check(k, relevant);
        return (double)ranking.Take(k).Count(relevant.Contains) / relevant.Count;
    }

    /// <summary>1 / rank of the first relevant item, or 0 when there is none in the first k results.</summary>
    public static double ReciprocalRankAt(int k, IReadOnlyList<string> ranking, IReadOnlySet<string> relevant)
    {
        Check(k, relevant);
        for (var i = 0; i < Math.Min(k, ranking.Count); i++)
        {
            if (relevant.Contains(ranking[i]))
            {
                return 1.0 / (i + 1);
            }
        }

        return 0;
    }

    /// <summary>Discounted gain of the first k results, divided by the gain of a perfect ranking.</summary>
    public static double NdcgAt(int k, IReadOnlyList<string> ranking, IReadOnlySet<string> relevant)
    {
        Check(k, relevant);
        var gain = ranking.Take(k).Select((id, i) => relevant.Contains(id) ? Discount(i) : 0).Sum();
        var ideal = Enumerable.Range(0, Math.Min(k, relevant.Count)).Sum(Discount);
        return gain / ideal;
    }

    private static double Discount(int index) => 1.0 / Math.Log2(index + 2);

    private static void Check(int k, IReadOnlySet<string> relevant)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(k);
        if (relevant.Count == 0)
        {
            throw new ArgumentException("Ranking metrics are undefined without a relevant item.", nameof(relevant));
        }
    }
}
