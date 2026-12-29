namespace RagStarter.UnitTests;

public class CitationValidatorTests
{
    private static readonly string[] Retrieved = ["backups#0", "backups#1", "on-call#2"];

    [Fact]
    public void Retrieved_ids_are_accepted_once_each_in_order_of_use()
    {
        var check = CitationValidator.Check("A [on-call#2]. B [backups#0]. C [on-call#2].", Retrieved);

        Assert.True(check.IsAcceptable);
        Assert.Equal(["on-call#2", "backups#0"], check.Valid);
    }

    [Theory]
    [InlineData("A [backups#0, on-call#2].")]
    [InlineData("A [backups#0; on-call#2].")]
    [InlineData("A [backups#0][on-call#2].")]
    public void Several_ids_can_be_cited_together(string answer) =>
        Assert.Equal(["backups#0", "on-call#2"], CitationValidator.Check(answer, Retrieved).Valid);

    [Fact]
    public void One_invented_id_rejects_an_answer_with_valid_ones()
    {
        var check = CitationValidator.Check("A [backups#0]. B [backups#7].", Retrieved);

        Assert.False(check.IsAcceptable);
        Assert.Equal(["backups#7"], check.Unknown);
    }

    [Theory]
    [InlineData("No citation at all.")]
    [InlineData("An ID without brackets: backups#0.")]
    [InlineData("Footnote style [1].")]
    [InlineData("Unrelated brackets [see above].")]
    [InlineData("")]
    public void Answer_without_a_citation_is_not_acceptable(string answer)
    {
        var check = CitationValidator.Check(answer, Retrieved);

        Assert.False(check.IsAcceptable);
        Assert.Empty(check.Valid);
    }

    [Theory]
    [InlineData("[Backups#0]")]
    [InlineData("[chunk backups#0]")]
    [InlineData("[backups#00]")]
    public void Altered_id_counts_as_unknown_instead_of_being_ignored(string citation) =>
        Assert.Single(CitationValidator.Check($"A [backups#0]. B {citation}.", Retrieved).Unknown);
}
