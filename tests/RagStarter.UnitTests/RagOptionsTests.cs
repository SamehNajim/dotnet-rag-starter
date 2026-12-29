namespace RagStarter.UnitTests;

public class RagOptionsTests
{
    [Fact]
    public void Defaults_are_valid() => new RagOptions().Validate();

    [Fact]
    public void Overlap_must_be_smaller_than_the_chunk_or_splitting_would_never_end()
    {
        var options = new RagOptions { Chunking = { MaxWords = 20, OverlapWords = 20 } };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    [Fact]
    public void Dimensions_above_the_index_limit_are_rejected()
    {
        var options = new RagOptions { Embedding = { Dimensions = 3072 } };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }
}
