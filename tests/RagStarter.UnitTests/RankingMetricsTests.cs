using RagStarter.Eval;

namespace RagStarter.UnitTests;

public class RankingMetricsTests
{
    private static readonly string[] Ranking = ["a", "b", "c", "d", "e"];

    [Theory]
    [InlineData(1, 0.0)]
    [InlineData(2, 1.0 / 3)]
    [InlineData(4, 2.0 / 3)]
    [InlineData(99, 2.0 / 3)]
    public void Recall_counts_found_items_against_all_relevant_items(int k, double expected) =>
        Assert.Equal(expected, RankingMetrics.RecallAt(k, Ranking, new HashSet<string> { "b", "d", "missing" }), 12);

    [Fact]
    public void Reciprocal_rank_uses_the_first_relevant_item() =>
        Assert.Equal(0.5, RankingMetrics.ReciprocalRankAt(10, Ranking, new HashSet<string> { "d", "b" }));

    [Fact]
    public void Reciprocal_rank_is_zero_beyond_the_cutoff() =>
        Assert.Equal(0, RankingMetrics.ReciprocalRankAt(2, Ranking, new HashSet<string> { "c" }));

    [Fact]
    public void Ndcg_matches_a_hand_computed_value()
    {
        // Relevant at ranks 2 and 4 of 5, three relevant in total.
        // DCG  = 1/log2(3) + 1/log2(5)             = 0.6309298 + 0.4306766 = 1.0616063
        // IDCG = 1/log2(2) + 1/log2(3) + 1/log2(4) = 1 + 0.6309298 + 0.5   = 2.1309298
        var ndcg = RankingMetrics.NdcgAt(5, Ranking, new HashSet<string> { "b", "d", "missing" });

        Assert.Equal(0.4981892, ndcg, 6);
    }

    [Fact]
    public void Ndcg_is_one_for_a_perfect_ranking_even_when_k_is_smaller_than_the_relevant_set() =>
        Assert.Equal(1, RankingMetrics.NdcgAt(2, Ranking, new HashSet<string> { "a", "b", "c" }), 12);

    [Fact]
    public void Question_without_relevant_items_is_an_error_instead_of_a_score() =>
        Assert.Throws<ArgumentException>(() => RankingMetrics.RecallAt(5, Ranking, new HashSet<string>()));

    [Fact]
    public void Bootstrap_of_a_constant_difference_has_no_spread()
    {
        var difference = PairedBootstrap.Compare([0.75, 1.0, 0.5], [0.5, 0.75, 0.25]);

        Assert.Equal(new MeanDifference(0.25, 0.25, 0.25), difference);
        Assert.True(difference.ExcludesZero);
    }

    [Fact]
    public void Bootstrap_of_opposite_differences_contains_zero()
    {
        var difference = PairedBootstrap.Compare([1, 0, 1, 0], [0, 1, 0, 1]);

        Assert.Equal(0, difference.Mean);
        Assert.False(difference.ExcludesZero);
    }
}
