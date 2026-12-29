using System.Text.RegularExpressions;

namespace RagStarter;

/// <param name="Valid">Distinct cited IDs that were retrieved, in order of first use.</param>
/// <param name="Unknown">Distinct cited IDs that were not retrieved.</param>
public sealed record CitationCheck(IReadOnlyList<string> Valid, IReadOnlyList<string> Unknown)
{
    public bool IsAcceptable => Valid.Count > 0 && Unknown.Count == 0;
}

/// <summary>
/// Checks that every cited chunk ID was retrieved. It does not check that the chunk supports the sentence.
/// </summary>
public static partial class CitationValidator
{
    public static CitationCheck Check(string answer, IEnumerable<string> retrievedIds)
    {
        ArgumentNullException.ThrowIfNull(answer);

        var retrieved = retrievedIds.ToHashSet(StringComparer.Ordinal);
        var cited = BracketPattern().Matches(answer)
            .SelectMany(m => m.Groups[1].Value.Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Where(token => ChunkNumberPattern().IsMatch(token))
            .Distinct(StringComparer.Ordinal)
            .ToLookup(retrieved.Contains);

        return new CitationCheck([.. cited[true]], [.. cited[false]]);
    }

    [GeneratedRegex(@"\[([^\[\]]+)\]")]
    private static partial Regex BracketPattern();

    // Deliberately loose: "[Chunk backups#2]" counts as a citation attempt and fails, instead of being ignored.
    [GeneratedRegex(@"#\d")]
    private static partial Regex ChunkNumberPattern();
}
