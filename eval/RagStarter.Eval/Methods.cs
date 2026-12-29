namespace RagStarter.Eval;

public static class Methods
{
    public const string Vector = "vector";
    public const string FullTextAll = "full-text, all terms";
    public const string FullTextAny = "full-text, any term";
    public const string HybridAll = "hybrid, all terms";
    public const string HybridAny = "hybrid, any term";

    public static IReadOnlyList<Method> All { get; } =
    [
        new(Vector, SearchMode.Vector, FullTextMatch.AnyTerm),
        new(FullTextAll, SearchMode.FullText, FullTextMatch.AllTerms),
        new(FullTextAny, SearchMode.FullText, FullTextMatch.AnyTerm),
        new(HybridAll, SearchMode.Hybrid, FullTextMatch.AllTerms),
        new(HybridAny, SearchMode.Hybrid, FullTextMatch.AnyTerm),
    ];

    /// <summary>Full-text search does not use embeddings, so a prefix change can only affect these.</summary>
    public static IReadOnlyList<Method> UsingEmbeddings { get; } = [.. All.Where(m => m.Mode != SearchMode.FullText)];
}
