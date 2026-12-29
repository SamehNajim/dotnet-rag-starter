using Microsoft.Extensions.AI;

namespace RagStarter.Eval;

public sealed record Method(string Name, SearchMode Mode, FullTextMatch Match);

public sealed record Variant(int MaxWords, bool UsePrefixes, IReadOnlyList<Method> Methods);

public sealed record QuestionScore(
    string QuestionId,
    string Category,
    double RecallAt1,
    double RecallAt5,
    double ReciprocalRank,
    double Ndcg,
    double RecallInBudget,
    int WordsInTop5,
    IReadOnlyList<string> Ranking);

public sealed record MethodResult(string Method, IReadOnlyList<QuestionScore> Scores);

public sealed record GateSample(string QuestionId, bool IsAnswerable, double TopSimilarity);

public sealed record VariantResult(
    int MaxWords,
    bool UsePrefixes,
    int ChunkCount,
    double MeanChunkWords,
    IReadOnlyList<MethodResult> Methods,
    IReadOnlyList<GateSample> GateSamples)
{
    public MethodResult this[string method] => Methods.Single(m => m.Method == method);
}

public sealed class EvalRun(
    PgVectorStore store,
    IEmbeddingGenerator<string, Embedding<float>> generator,
    IReadOnlyList<MarkdownDocument> corpus,
    IReadOnlyList<EvalQuestion> questions)
{
    public const int Depth = 10;
    public const int WordBudget = 200;

    public async Task<VariantResult> RunAsync(Variant variant, CancellationToken cancellationToken)
    {
        var options = CreateOptions(variant, FullTextMatch.AnyTerm);
        var chunks = corpus.SelectMany(d => MarkdownChunker.Split(d, options.Chunking)).ToList();
        var relevant = questions.Where(q => q.IsAnswerable)
            .ToDictionary(q => q.Id, q => EvalData.FindRelevantChunks(q, chunks));

        // An interrupted earlier run may have left documents that no longer exist in the corpus.
        await store.DeleteCollectionAsync(options.Collection, cancellationToken);
        try
        {
            var ingestor = new DocumentIngestor(store, new TextEmbedder(generator, options), options);
            foreach (var document in corpus)
            {
                await ingestor.IngestAsync(document, cancellationToken);
            }

            var methods = new List<MethodResult>();
            foreach (var method in variant.Methods)
            {
                var retriever = CreateRetriever(CreateOptions(variant, method.Match));
                var scores = new List<QuestionScore>();
                foreach (var question in questions.Where(q => q.IsAnswerable))
                {
                    var found = await retriever.SearchAsync(question.Text, method.Mode, Depth, cancellationToken);
                    scores.Add(Score(question, found, relevant[question.Id]));
                }

                methods.Add(new MethodResult(method.Name, scores));
            }

            var gate = new List<GateSample>();
            var vectorRetriever = CreateRetriever(options);
            foreach (var question in questions)
            {
                var found = await vectorRetriever.SearchAsync(question.Text, SearchMode.Vector, 1, cancellationToken);
                gate.Add(new GateSample(question.Id, question.IsAnswerable, found.TopSimilarity!.Value));
            }

            return new VariantResult(
                variant.MaxWords,
                variant.UsePrefixes,
                chunks.Count,
                chunks.Average(c => MarkdownChunker.CountWords(c.Text)),
                methods,
                gate);
        }
        finally
        {
            await store.DeleteCollectionAsync(options.Collection, CancellationToken.None);
        }
    }

    public static QuestionScore Score(EvalQuestion question, SearchResult found, IReadOnlySet<string> relevant)
    {
        var ranking = found.Hits.Select(h => h.Chunk.Id).ToList();
        return new QuestionScore(
            question.Id,
            question.Category,
            RankingMetrics.RecallAt(1, ranking, relevant),
            RankingMetrics.RecallAt(5, ranking, relevant),
            RankingMetrics.ReciprocalRankAt(Depth, ranking, relevant),
            RankingMetrics.NdcgAt(Depth, ranking, relevant),
            RecallInBudget(found.Hits, relevant),
            found.Hits.Take(5).Sum(h => MarkdownChunker.CountWords(h.Chunk.Text)),
            ranking);
    }

    /// <summary>
    /// Recall over the best chunks that fit into a fixed number of words. Recall@5 favours large chunks,
    /// because five of them carry more text; this compares chunk sizes at the same prompt cost.
    /// </summary>
    private static double RecallInBudget(IReadOnlyList<SearchHit> hits, IReadOnlySet<string> relevant)
    {
        var words = 0;
        var fitting = hits.TakeWhile(h => (words += MarkdownChunker.CountWords(h.Chunk.Text)) <= WordBudget);
        return (double)fitting.Count(h => relevant.Contains(h.Chunk.Id)) / relevant.Count;
    }

    private Retriever CreateRetriever(RagOptions options) => new(store, new TextEmbedder(generator, options), options);

    private static RagOptions CreateOptions(Variant variant, FullTextMatch match)
    {
        var options = new RagOptions
        {
            Collection = $"eval-{variant.MaxWords}-{(variant.UsePrefixes ? "prefixed" : "plain")}",
            Chunking = { MaxWords = variant.MaxWords, OverlapWords = 0 },
            Retrieval = { FullTextMatch = match },
        };
        if (!variant.UsePrefixes)
        {
            options.Embedding.QueryPrefix = options.Embedding.DocumentPrefix = string.Empty;
        }

        options.Validate();
        return options;
    }
}
