using System.Text.RegularExpressions;

namespace RagStarter;

/// <summary>A Markdown source document. The ID becomes part of every citation, so its format is restricted.</summary>
public sealed partial record MarkdownDocument
{
    public MarkdownDocument(string id, string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        if (!IsValidId(id))
        {
            throw new ArgumentException(
                "A document ID must be 1 to 100 lowercase letters, digits or hyphens, starting with a letter or digit.",
                nameof(id));
        }

        Id = id;
        Markdown = markdown.ReplaceLineEndings("\n");
    }

    public string Id { get; }

    public string Markdown { get; }

    public static bool IsValidId(string? id) => id is not null && IdPattern().IsMatch(id);

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9-]{0,99}\z")]
    private static partial Regex IdPattern();
}

/// <param name="Heading">Document title and section path, for example <c>Backups &gt; Restore</c>.</param>
public sealed record Chunk(string DocumentId, int Index, string Heading, string Text)
{
    /// <summary>The value the model must cite.</summary>
    public string Id => $"{DocumentId}#{Index}";
}

public enum SearchMode
{
    Vector,
    FullText,
    Hybrid,
}

public enum FullTextMatch
{
    /// <summary>Every query term must occur in the chunk (PostgreSQL's default for plain text).</summary>
    AllTerms,

    /// <summary>One matching term is enough; ranking decides the order.</summary>
    AnyTerm,
}

/// <param name="Score">Comparable only within one result: cosine similarity, ts_rank or a fused rank score.</param>
public sealed record SearchHit(Chunk Chunk, double Score);

/// <param name="TopSimilarity">
/// Highest cosine similarity found by the vector leg, or null when vector search did not run or found nothing.
/// Fused scores say nothing about absolute relevance, so this is what the refusal gate uses.
/// </param>
public sealed record SearchResult(IReadOnlyList<SearchHit> Hits, double? TopSimilarity);
