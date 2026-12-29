using RagStarter.Eval;

namespace RagStarter.UnitTests;

public class EvalDataTests
{
    private static readonly string EvalDirectory = FindEvalDirectory();

    [Theory]
    [InlineData(40)]
    [InlineData(120)]
    public void Every_label_resolves_to_a_chunk_at_both_evaluated_sizes(int maxWords)
    {
        var chunks = EvalData.LoadCorpus(Path.Combine(EvalDirectory, "corpus"))
            .SelectMany(d => MarkdownChunker.Split(d, new ChunkingOptions { MaxWords = maxWords, OverlapWords = 0 }))
            .ToList();
        var questions = EvalData.LoadQuestions(Path.Combine(EvalDirectory, "questions.json"));

        Assert.All(questions.Where(q => q.IsAnswerable), q => Assert.NotEmpty(EvalData.FindRelevantChunks(q, chunks)));
        Assert.Equal(questions.Count, questions.Select(q => q.Id).Distinct().Count());
        Assert.All(questions, q => Assert.Equal(q.Category == "unanswerable", !q.IsAnswerable));
    }

    [Fact]
    public void Evidence_that_no_chunk_contains_is_an_error()
    {
        var question = new EvalQuestion("q", "c", "?", [new Evidence("doc", "not there")]);

        Assert.Throws<InvalidDataException>(
            () => EvalData.FindRelevantChunks(question, [new Chunk("doc", 0, "h", "something else")]));
    }

    [Fact]
    public void Evidence_matches_across_line_breaks_but_only_in_its_own_document()
    {
        var question = new EvalQuestion("q", "c", "?", [new Evidence("doc", "one two")]);
        Chunk[] chunks = [new("doc", 0, "h", "one\ntwo"), new("other", 0, "h", "one two")];

        Assert.Equal(["doc#0"], EvalData.FindRelevantChunks(question, chunks));
    }

    [Fact]
    public void Budget_recall_stops_at_the_first_chunk_that_does_not_fit()
    {
        var question = new EvalQuestion("q", "c", "?", []);
        var filler = string.Join(' ', Enumerable.Repeat("w", 150));
        var found = new SearchResult(
            [new(new("d", 0, "h", filler), 3), new(new("d", 1, "h", filler), 2), new(new("d", 2, "h", "w"), 1)], null);

        var score = EvalRun.Score(question, found, new HashSet<string> { "d#0", "d#2" });

        Assert.Equal(0.5, score.RecallInBudget);
        Assert.Equal(1, score.RecallAt5);
        Assert.Equal(301, score.WordsInTop5);
    }

    private static string FindEvalDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "RagStarter.slnx")))
        {
            directory = directory.Parent ?? throw new DirectoryNotFoundException("Repository root not found.");
        }

        return Path.Combine(directory.FullName, "eval");
    }
}
