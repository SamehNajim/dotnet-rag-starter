using System.Text.RegularExpressions;

namespace RagStarter;

/// <summary>
/// Packs whole Markdown blocks (paragraphs, lists, fenced code) into chunks of at most
/// <see cref="ChunkingOptions.MaxWords"/> words. Only a block that is too long by itself is cut.
/// </summary>
public static partial class MarkdownChunker
{
    public static IReadOnlyList<Chunk> Split(MarkdownDocument document, ChunkingOptions options)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);

        var chunks = new List<Chunk>();
        var parts = new List<string>();
        var words = 0;
        var heading = string.Empty;

        void Flush()
        {
            if (parts.Count > 0)
            {
                chunks.Add(new Chunk(document.Id, chunks.Count, heading, string.Join("\n\n", parts)));
                parts.Clear();
                words = 0;
            }
        }

        foreach (var block in ReadBlocks(document))
        {
            var blockWords = CountWords(block.Text);
            var headingWords = block.OpensSection ? CountWords(block.HeadingLine) : 0;

            if (words + headingWords + blockWords > options.MaxWords)
            {
                Flush();
            }

            if (parts.Count == 0)
            {
                // The path already names the section, so the first heading is not repeated in the text.
                heading = block.HeadingPath;
            }
            else if (block.OpensSection)
            {
                parts.Add(block.HeadingLine);
                words += headingWords;
            }

            if (blockWords > options.MaxWords)
            {
                foreach (var piece in SplitLongBlock(block.Text, options))
                {
                    parts.Add(piece);
                    Flush();
                }
            }
            else
            {
                parts.Add(block.Text);
                words += blockWords;
            }
        }

        Flush();
        return chunks;
    }

    public static int CountWords(string text) => WordPattern().Count(text);

    private static IEnumerable<string> SplitLongBlock(string text, ChunkingOptions options)
    {
        // Slicing between word positions keeps the original whitespace, which matters in code and tables.
        var matches = WordPattern().Matches(text);
        var step = options.MaxWords - options.OverlapWords;

        for (var start = 0; ; start += step)
        {
            var end = Math.Min(start + options.MaxWords, matches.Count);
            var last = matches[end - 1];
            yield return text[matches[start].Index..(last.Index + last.Length)];

            if (end == matches.Count)
            {
                yield break;
            }
        }
    }

    private static IEnumerable<Block> ReadBlocks(MarkdownDocument document)
    {
        var headings = new List<(int Level, string Text)>();
        var opensSection = false;
        var headingLine = string.Empty;
        var lines = new List<string>();
        string? fence = null;

        Block? Take()
        {
            if (lines.Count == 0)
            {
                return null;
            }

            var path = headings.Count == 0 ? document.Id : string.Join(" > ", headings.Select(h => h.Text));
            var block = new Block(path, headingLine, opensSection, string.Join('\n', lines));
            lines.Clear();
            opensSection = false;
            return block;
        }

        foreach (var line in document.Markdown.Split('\n').Select(l => l.TrimEnd()))
        {
            if (fence is not null)
            {
                lines.Add(line);
                if (IsClosingFence(line, fence))
                {
                    fence = null;
                }

                continue;
            }

            var fenceMatch = FencePattern().Match(line);
            if (fenceMatch.Success)
            {
                fence = fenceMatch.Groups[1].Value;
                lines.Add(line);
                continue;
            }

            var headingMatch = HeadingPattern().Match(line);
            if (headingMatch.Success || line.Length == 0)
            {
                if (Take() is { } block)
                {
                    yield return block;
                }

                if (headingMatch.Success)
                {
                    var level = headingMatch.Groups[1].Length;
                    headings.RemoveAll(h => h.Level >= level);
                    headings.Add((level, headingMatch.Groups[2].Value));
                    headingLine = line;
                    opensSection = true;
                }

                continue;
            }

            lines.Add(line);
        }

        if (Take() is { } final)
        {
            yield return final;
        }
    }

    private static bool IsClosingFence(string line, string opening)
    {
        var trimmed = line.Trim();
        return trimmed.Length >= opening.Length && trimmed.All(c => c == opening[0]);
    }

    [GeneratedRegex(@"\S+")]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"^ {0,3}(#{1,6})\s+(.+?)(?:\s+#+)?$")]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"^\s*(`{3,}|~{3,})")]
    private static partial Regex FencePattern();

    private sealed record Block(string HeadingPath, string HeadingLine, bool OpensSection, string Text);
}
