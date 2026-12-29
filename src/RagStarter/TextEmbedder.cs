using Microsoft.Extensions.AI;

namespace RagStarter;

/// <summary>Applies the model's task prefixes and checks what comes back.</summary>
public sealed class TextEmbedder(IEmbeddingGenerator<string, Embedding<float>> generator, RagOptions options)
{
    private const int BatchSize = 32;

    public async Task<ReadOnlyMemory<float>> EmbedQueryAsync(string query, CancellationToken cancellationToken = default)
    {
        var vectors = await EmbedAsync([options.Embedding.QueryPrefix + query], cancellationToken);
        return vectors[0];
    }

    public async Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedChunksAsync(
        IReadOnlyList<Chunk> chunks, CancellationToken cancellationToken = default)
    {
        var vectors = new List<ReadOnlyMemory<float>>(chunks.Count);
        foreach (var batch in chunks.Chunk(BatchSize))
        {
            // The heading path gives a short chunk the context it lost when the document was cut.
            var inputs = batch.Select(c => $"{options.Embedding.DocumentPrefix}{c.Heading}\n\n{c.Text}").ToList();
            vectors.AddRange(await EmbedAsync(inputs, cancellationToken));
        }

        return vectors;
    }

    private async Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedAsync(
        IReadOnlyList<string> inputs, CancellationToken cancellationToken)
    {
        var embeddings = await generator.GenerateAsync(inputs, cancellationToken: cancellationToken);
        if (embeddings.Count != inputs.Count)
        {
            throw new InvalidOperationException(
                $"The embedding provider returned {embeddings.Count} vectors for {inputs.Count} inputs.");
        }

        if (embeddings.FirstOrDefault(e => e.Vector.Length != options.Embedding.Dimensions) is { } wrong)
        {
            throw new InvalidOperationException(
                $"{options.Embedding.Model} returned {wrong.Vector.Length} dimensions but " +
                $"{options.Embedding.Dimensions} are configured.");
        }

        return [.. embeddings.Select(e => e.Vector)];
    }
}
