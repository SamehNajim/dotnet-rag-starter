using Microsoft.Extensions.AI;

namespace RagStarter.Eval;

/// <summary>Embeds each distinct text once per run. The same questions are searched with every method.</summary>
internal sealed class MemoizingEmbeddingGenerator(IEmbeddingGenerator<string, Embedding<float>> inner)
    : DelegatingEmbeddingGenerator<string, Embedding<float>>(inner)
{
    private readonly Dictionary<string, Embedding<float>> _known = new(StringComparer.Ordinal);

    public override async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        var inputs = values.ToList();
        var missing = inputs.Where(v => !_known.ContainsKey(v)).Distinct(StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            var generated = await base.GenerateAsync(missing, options, cancellationToken);
            foreach (var (text, embedding) in missing.Zip(generated))
            {
                _known[text] = embedding;
            }
        }

        return new GeneratedEmbeddings<Embedding<float>>(inputs.Select(v => _known[v]));
    }
}
