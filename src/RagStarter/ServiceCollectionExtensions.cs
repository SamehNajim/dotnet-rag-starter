using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using OllamaSharp;

namespace RagStarter;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRag(this IServiceCollection services, string connectionString, RagOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        return services
            .AddSingleton(options)
            .AddSingleton(_ => PgVectorStore.CreateDataSource(connectionString))
            .AddSingleton<PgVectorStore>()
            .AddSingleton<TextEmbedder>()
            .AddSingleton<DocumentIngestor>()
            .AddSingleton<IRetriever, Retriever>()
            .AddSingleton<AnswerService>();
    }

    /// <summary>
    /// The only provider-specific code. To use another provider, register its
    /// <see cref="IEmbeddingGenerator{TInput,TEmbedding}"/> and <see cref="IChatClient"/> instead.
    /// </summary>
    public static IServiceCollection AddOllama(this IServiceCollection services, Uri endpoint) => services
        .AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
            p => CreateClient(endpoint, p.GetRequiredService<RagOptions>().Embedding.Model))
        .AddSingleton<IChatClient>(
            p => CreateClient(endpoint, p.GetRequiredService<RagOptions>().Answer.ChatModel));

    private static OllamaApiClient CreateClient(Uri endpoint, string model) =>
        // Loading a model from disk can take longer than HttpClient's default of 100 seconds.
        new(new HttpClient { BaseAddress = endpoint, Timeout = TimeSpan.FromMinutes(5) }, model);
}
