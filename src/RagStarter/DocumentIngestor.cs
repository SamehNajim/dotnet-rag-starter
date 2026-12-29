using System.Security.Cryptography;
using System.Text.Json;

namespace RagStarter;

public enum IngestStatus
{
    Stored,
    Unchanged,
    Empty,
}

public sealed record IngestResult(IngestStatus Status, int ChunkCount);

public sealed class DocumentIngestor(PgVectorStore store, TextEmbedder embedder, RagOptions options)
{
    public async Task<IngestResult> IngestAsync(MarkdownDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var chunks = MarkdownChunker.Split(document, options.Chunking);
        if (chunks.Count == 0)
        {
            return new IngestResult(IngestStatus.Empty, 0);
        }

        var fingerprint = Fingerprint(document);
        if (await store.GetFingerprintAsync(options.Collection, document.Id, cancellationToken) == fingerprint)
        {
            return new IngestResult(IngestStatus.Unchanged, chunks.Count);
        }

        // Embedding is the slow part, so it happens before the transaction opens.
        var vectors = await embedder.EmbedChunksAsync(chunks, cancellationToken);
        await store.ReplaceDocumentAsync(
            options.Collection, document.Id, fingerprint, [.. chunks.Zip(vectors)], cancellationToken);
        return new IngestResult(IngestStatus.Stored, chunks.Count);
    }

    /// <summary>Covers everything that changes the stored rows, so new settings also cause a re-embed.</summary>
    private string Fingerprint(MarkdownDocument document)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            document.Markdown,
            options.Chunking.MaxWords,
            options.Chunking.OverlapWords,
            options.Embedding.Model,
            options.Embedding.Dimensions,
            options.Embedding.DocumentPrefix,
        });
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }
}
