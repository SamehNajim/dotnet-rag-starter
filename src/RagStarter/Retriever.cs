namespace RagStarter;

public interface IRetriever
{
    Task<SearchResult> SearchAsync(string query, SearchMode mode, int limit, CancellationToken cancellationToken = default);
}

public sealed class Retriever(PgVectorStore store, TextEmbedder embedder, RagOptions options) : IRetriever
{
    public async Task<SearchResult> SearchAsync(
        string query, SearchMode mode, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        switch (mode)
        {
            case SearchMode.Vector:
                var nearest = await VectorAsync(query, limit, cancellationToken);
                return new SearchResult(nearest, TopScore(nearest));

            case SearchMode.FullText:
                return new SearchResult(await FullTextAsync(query, limit, cancellationToken), TopSimilarity: null);

            case SearchMode.Hybrid:
                var candidates = Math.Max(limit, options.Retrieval.CandidateCount);
                var vectorTask = VectorAsync(query, candidates, cancellationToken);
                var fullTextTask = FullTextAsync(query, candidates, cancellationToken);
                await Task.WhenAll(vectorTask, fullTextTask);
                return Fuse(await vectorTask, await fullTextTask, limit);

            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown search mode.");
        }
    }

    private SearchResult Fuse(IReadOnlyList<SearchHit> vector, IReadOnlyList<SearchHit> fullText, int limit)
    {
        var chunks = vector.Concat(fullText).DistinctBy(h => h.Chunk.Id).ToDictionary(h => h.Chunk.Id, h => h.Chunk);
        var fused = ReciprocalRankFusion.Fuse(
            options.Retrieval.RrfK,
            [.. vector.Select(h => h.Chunk.Id)],
            [.. fullText.Select(h => h.Chunk.Id)]);

        return new SearchResult(
            [.. fused.Take(limit).Select(f => new SearchHit(chunks[f.Id], f.Score))],
            TopScore(vector));
    }

    private async Task<IReadOnlyList<SearchHit>> VectorAsync(string query, int limit, CancellationToken cancellationToken)
    {
        var vector = await embedder.EmbedQueryAsync(query, cancellationToken);
        return await store.VectorSearchAsync(options.Collection, vector, limit, cancellationToken);
    }

    private Task<IReadOnlyList<SearchHit>> FullTextAsync(string query, int limit, CancellationToken cancellationToken) =>
        store.FullTextSearchAsync(options.Collection, query, options.Retrieval.FullTextMatch, limit, cancellationToken);

    private static double? TopScore(IReadOnlyList<SearchHit> hits) => hits.Count == 0 ? null : hits[0].Score;
}
