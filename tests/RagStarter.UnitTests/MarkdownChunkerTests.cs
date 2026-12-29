namespace RagStarter.UnitTests;

public class MarkdownChunkerTests
{
    private static IReadOnlyList<Chunk> Split(string markdown, int maxWords = 20, int overlap = 0) =>
        MarkdownChunker.Split(
            new MarkdownDocument("doc", markdown), new ChunkingOptions { MaxWords = maxWords, OverlapWords = overlap });

    private static string Words(int count, string prefix = "w") =>
        string.Join(' ', Enumerable.Range(1, count).Select(i => $"{prefix}{i}"));

    [Theory]
    [InlineData("")]
    [InlineData("  \n\n \t \n")]
    [InlineData("# Only a title\n\n## And a section")]
    public void Document_without_body_text_has_no_chunks(string markdown) => Assert.Empty(Split(markdown));

    [Fact]
    public void Short_document_is_one_chunk_with_inner_headings_kept_in_the_text()
    {
        var chunk = Assert.Single(Split("# Title\n\nIntro.\n\n## Part\n\nBody."));

        Assert.Equal("doc#0", chunk.Id);
        Assert.Equal("Title", chunk.Heading);
        Assert.Equal("Intro.\n\n## Part\n\nBody.", chunk.Text);
    }

    [Fact]
    public void Block_that_fits_exactly_is_kept_and_one_more_word_starts_a_new_chunk()
    {
        var exact = Split($"{Words(12, "a")}\n\n{Words(8, "b")}");
        var over = Split($"{Words(12, "a")}\n\n{Words(9, "b")}");

        Assert.Single(exact);
        Assert.Equal([Words(12, "a"), Words(9, "b")], over.Select(c => c.Text));
        Assert.Equal([0, 1], over.Select(c => c.Index));
    }

    [Fact]
    public void Heading_moves_with_the_text_it_introduces()
    {
        var chunks = Split($"# T\n\n{Words(18)}\n\n## Next\n\nBody of next.");

        Assert.DoesNotContain("Next", chunks[0].Text, StringComparison.Ordinal);
        Assert.Equal("T > Next", chunks[1].Heading);
        Assert.Equal("Body of next.", chunks[1].Text);
    }

    [Fact]
    public void Heading_path_drops_deeper_levels_when_a_section_ends()
    {
        var chunks = Split($"# T\n\n## A\n\n### A1\n\n{Words(20)}\n\n## B\n\n{Words(20)}");

        Assert.Equal(["T > A > A1", "T > B"], chunks.Select(c => c.Heading));
    }

    [Fact]
    public void Text_before_any_heading_uses_the_document_id() => Assert.Equal("doc", Split("No heading.")[0].Heading);

    [Fact]
    public void Long_block_is_cut_with_overlap_and_no_word_is_lost()
    {
        var chunks = Split(Words(45), maxWords: 20, overlap: 5);

        Assert.Equal(3, chunks.Count);
        Assert.StartsWith("w1 ", chunks[0].Text, StringComparison.Ordinal);
        Assert.EndsWith(" w20", chunks[0].Text, StringComparison.Ordinal);
        Assert.StartsWith("w16 ", chunks[1].Text, StringComparison.Ordinal);
        Assert.EndsWith(" w35", chunks[1].Text, StringComparison.Ordinal);
        Assert.StartsWith("w31 ", chunks[2].Text, StringComparison.Ordinal);
        Assert.EndsWith(" w45", chunks[2].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Hash_lines_and_blank_lines_inside_a_code_fence_are_not_structure()
    {
        var chunk = Assert.Single(Split("# T\n\n```bash\n# a comment\n\nrun it\n```"));

        Assert.Equal("T", chunk.Heading);
        Assert.Equal("```bash\n# a comment\n\nrun it\n```", chunk.Text);
    }

    [Fact]
    public void Fence_is_closed_only_by_a_marker_of_the_same_kind_and_length()
    {
        var chunk = Assert.Single(Split("````\n```\n# inside\n~~~~\n````"));

        Assert.Contains("# inside", chunk.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Unclosed_fence_runs_to_the_end() => Assert.Equal("```\n# x\n\ny", Assert.Single(Split("```\n# x\n\ny")).Text);

    [Fact]
    public void Windows_line_endings_give_the_same_chunks()
    {
        const string Markdown = "# T\n\nOne.\n\n## S\n\nTwo.";

        Assert.Equal(Split(Markdown), Split(Markdown.ReplaceLineEndings("\r\n")));
    }

    [Theory]
    [InlineData("Upper")]
    [InlineData("a b")]
    [InlineData("a#1")]
    [InlineData("a]")]
    [InlineData("-a")]
    [InlineData("a\n")]
    [InlineData("")]
    public void Document_id_that_could_break_a_citation_is_rejected(string id) =>
        Assert.Throws<ArgumentException>(() => new MarkdownDocument(id, "text"));
}
