namespace RagStarter;

/// <summary>
/// Defaults come from the runs in <c>eval/results</c>, which use short synthetic documents and nomic-embed-text.
/// Measure again with your own documents and model before relying on them.
/// </summary>
public sealed class RagOptions
{
    public const string SectionName = "Rag";

    /// <summary>Partition key for all stored rows.</summary>
    public string Collection { get; set; } = "default";

    public ChunkingOptions Chunking { get; set; } = new();

    public EmbeddingOptions Embedding { get; set; } = new();

    public RetrievalOptions Retrieval { get; set; } = new();

    public AnswerOptions Answer { get; set; } = new();

    public void Validate()
    {
        Require(!string.IsNullOrWhiteSpace(Collection), "Collection is required.");
        Require(Chunking.MaxWords is >= 10 and <= 1000, "Chunking.MaxWords must be between 10 and 1000.");
        Require(
            Chunking.OverlapWords >= 0 && Chunking.OverlapWords < Chunking.MaxWords,
            "Chunking.OverlapWords must be at least 0 and less than MaxWords.");
        Require(!string.IsNullOrWhiteSpace(Embedding.Model), "Embedding.Model is required.");

        // 2000 is the pgvector limit for an HNSW index on the vector type.
        Require(Embedding.Dimensions is >= 1 and <= 2000, "Embedding.Dimensions must be between 1 and 2000.");
        Require(Retrieval.CandidateCount is >= 1 and <= 200, "Retrieval.CandidateCount must be between 1 and 200.");
        Require(Retrieval.RrfK >= 1, "Retrieval.RrfK must be at least 1.");
        Require(Answer.ContextChunks is >= 1 and <= 50, "Answer.ContextChunks must be between 1 and 50.");
        Require(Answer.MinSimilarity is >= -1 and <= 1, "Answer.MinSimilarity must be between -1 and 1.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Invalid {SectionName} configuration: {message}");
        }
    }
}

public sealed class ChunkingOptions
{
    /// <summary>Target maximum, in whitespace-separated words. Headings kept inline count towards it.</summary>
    public int MaxWords { get; set; } = 40;

    /// <summary>Words repeated between pieces of a single block that is longer than <see cref="MaxWords"/>.</summary>
    public int OverlapWords { get; set; } = 10;
}

public sealed class EmbeddingOptions
{
    public string Model { get; set; } = "nomic-embed-text";

    public int Dimensions { get; set; } = 768;

    /// <summary>nomic-embed-text is trained with task prefixes. Other models need other values, or none.</summary>
    public string QueryPrefix { get; set; } = "search_query: ";

    public string DocumentPrefix { get; set; } = "search_document: ";
}

public sealed class RetrievalOptions
{
    public SearchMode DefaultMode { get; set; } = SearchMode.Hybrid;

    public FullTextMatch FullTextMatch { get; set; } = FullTextMatch.AllTerms;

    /// <summary>How many results each leg contributes to fusion.</summary>
    public int CandidateCount { get; set; } = 20;

    public int RrfK { get; set; } = 60;
}

public sealed class AnswerOptions
{
    public string ChatModel { get; set; } = "llama3.2:3b";

    public int ContextChunks { get; set; } = 5;

    /// <summary>Below this top cosine similarity the question is refused without calling the chat model.</summary>
    public double MinSimilarity { get; set; } = 0.55;

    public int MaxOutputTokens { get; set; } = 400;
}
