namespace RagStarter.UnitTests;

public class ReciprocalRankFusionTests
{
    [Fact]
    public void Scores_match_hand_computed_values()
    {
        var fused = ReciprocalRankFusion.Fuse(60, ["a", "b", "c"], ["b", "d"]);

        // b: 1/62 + 1/61, a: 1/61, d: 1/62, c: 1/63
        Assert.Equal(["b", "a", "d", "c"], fused.Select(f => f.Id));
        Assert.Equal(0.0325225, fused[0].Score, tolerance: 1e-7);
        Assert.Equal(0.0163934, fused[1].Score, tolerance: 1e-7);
        Assert.Equal(0.0161290, fused[2].Score, tolerance: 1e-7);
        Assert.Equal(0.0158730, fused[3].Score, tolerance: 1e-7);
    }

    [Fact]
    public void Ties_are_ordered_by_id() =>
        Assert.Equal(["a", "z"], ReciprocalRankFusion.Fuse(60, ["z"], ["a"]).Select(f => f.Id));

    [Fact]
    public void Empty_leg_keeps_the_order_of_the_other() =>
        Assert.Equal(["x", "y"], ReciprocalRankFusion.Fuse(60, ["x", "y"], []).Select(f => f.Id));

    [Fact]
    public void Repeated_id_counts_once_at_its_best_rank() =>
        Assert.Equal(1.0 / 61, Assert.Single(ReciprocalRankFusion.Fuse(60, ["a", "a"])).Score, 12);

    [Fact]
    public void No_results_fuse_to_nothing() => Assert.Empty(ReciprocalRankFusion.Fuse(60, [], []));

    [Fact]
    public void Non_positive_k_is_rejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ReciprocalRankFusion.Fuse(0, ["a"]));
}
