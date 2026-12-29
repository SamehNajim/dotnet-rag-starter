using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace RagStarter.TestSupport;

/// <summary>
/// Deterministic embeddings without a model: each word is hashed to one dimension and the vector is normalised.
/// Texts that share words are similar. It knows nothing about meaning, so never measure retrieval quality with it.
/// </summary>
public sealed partial class HashingEmbeddingGenerator(int dimensions) : IEmbeddingGenerator<string, Embedding<float>>
{
    /// <summary>Number of texts embedded so far.</summary>
    public int EmbeddedCount { get; private set; }

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        var embeddings = new GeneratedEmbeddings<Embedding<float>>(values.Select(v => new Embedding<float>(Embed(v))));
        EmbeddedCount += embeddings.Count;
        return Task.FromResult(embeddings);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private float[] Embed(string text)
    {
        var vector = new float[dimensions];
        foreach (Match word in WordPattern().Matches(text.ToLowerInvariant()))
        {
            vector[Hash(word.Value) % (uint)dimensions] += 1;
        }

        var length = MathF.Sqrt(vector.Sum(v => v * v));
        return length == 0 ? vector : [.. vector.Select(v => v / length)];
    }

    // FNV-1a. string.GetHashCode is randomised per process.
    private static uint Hash(string word) =>
        Encoding.UTF8.GetBytes(word).Aggregate(2166136261u, (hash, b) => unchecked((hash ^ b) * 16777619u));

    [GeneratedRegex(@"[a-z0-9]+")]
    private static partial Regex WordPattern();
}
