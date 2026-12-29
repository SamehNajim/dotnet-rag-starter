using System.Text.Json;
using System.Text.RegularExpressions;

namespace RagStarter.Eval;

/// <param name="Evidence">Empty for a question the corpus does not answer.</param>
public sealed record EvalQuestion(string Id, string Category, string Text, IReadOnlyList<Evidence> Evidence)
{
    public bool IsAnswerable => Evidence.Count > 0;
}

/// <summary>
/// A verbatim quotation. Labels refer to text instead of chunk IDs, so the same labels work for every chunk size.
/// </summary>
public sealed record Evidence(string Document, string Text);

public static partial class EvalData
{
    public static IReadOnlyList<MarkdownDocument> LoadCorpus(string directory) =>
        [.. Directory.EnumerateFiles(directory, "*.md")
            .Order(StringComparer.Ordinal)
            .Select(path => new MarkdownDocument(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)))];

    public static IReadOnlyList<EvalQuestion> LoadQuestions(string path) =>
        JsonSerializer.Deserialize<List<EvalQuestion>>(File.ReadAllText(path), JsonSerializerOptions.Web)
        ?? throw new InvalidDataException($"{path} is empty.");

    /// <summary>Finds the chunks that contain a question's evidence, and fails if any evidence is lost.</summary>
    public static IReadOnlySet<string> FindRelevantChunks(EvalQuestion question, IReadOnlyList<Chunk> chunks)
    {
        var relevant = new HashSet<string>(StringComparer.Ordinal);
        foreach (var evidence in question.Evidence)
        {
            var quotation = Normalize(evidence.Text);
            var matches = chunks
                .Where(c => c.DocumentId == evidence.Document && Normalize(c.Text).Contains(quotation, StringComparison.Ordinal))
                .Select(c => c.Id)
                .ToList();
            if (matches.Count == 0)
            {
                throw new InvalidDataException(
                    $"Question {question.Id}: no chunk of '{evidence.Document}' contains \"{evidence.Text}\".");
            }

            relevant.UnionWith(matches);
        }

        return relevant;
    }

    private static string Normalize(string text) => WhitespacePattern().Replace(text, " ");

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespacePattern();
}
