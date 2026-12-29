using Npgsql;
using RagStarter.TestSupport;

namespace RagStarter.IntegrationTests;

public sealed class RetrievalTests(PostgresFixture postgres)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private (DocumentIngestor Ingestor, Retriever Retriever, RagOptions Options, HashingEmbeddingGenerator Generator) Create(
        FullTextMatch match = FullTextMatch.AnyTerm)
    {
        var options = new RagOptions
        {
            Collection = Guid.NewGuid().ToString(),
            Chunking = { MaxWords = 20, OverlapWords = 0 },
            Embedding = { Dimensions = PostgresFixture.Dimensions, QueryPrefix = "", DocumentPrefix = "" },
            Retrieval = { FullTextMatch = match },
        };
        var generator = new HashingEmbeddingGenerator(PostgresFixture.Dimensions);
        var embedder = new TextEmbedder(generator, options);
        return (new(postgres.Store, embedder, options), new(postgres.Store, embedder, options), options, generator);
    }

    [Theory]
    [InlineData(SearchMode.Vector)]
    [InlineData(SearchMode.FullText)]
    [InlineData(SearchMode.Hybrid)]
    public async Task Every_mode_finds_the_matching_document(SearchMode mode)
    {
        var (ingestor, retriever, _, _) = Create();
        await ingestor.IngestAsync(new("backups", "# Backups\n\nNightly backups are kept for 35 days."), Token);
        await ingestor.IngestAsync(new("labels", "# Labels\n\nShipping labels are printed in A6."), Token);

        var result = await retriever.SearchAsync("nightly backups kept", mode, 5, Token);

        Assert.Equal(new Chunk("backups", 0, "Backups", "Nightly backups are kept for 35 days."), result.Hits[0].Chunk);
        Assert.Equal(mode == SearchMode.FullText, result.TopSimilarity is null);
    }

    [Fact]
    public async Task Hybrid_includes_a_chunk_that_vector_search_alone_misses()
    {
        // The hashing embedder counts "the"; full-text search ignores it as a stop word.
        var (ingestor, retriever, options, _) = Create();
        options.Retrieval.CandidateCount = 2;
        await ingestor.IngestAsync(new("lamp", "the the the lamp"), Token);
        await ingestor.IngestAsync(new("chair", "the the the chair"), Token);
        await ingestor.IngestAsync(new("exact", "PAY-1043 says a key was reused with another amount"), Token);

        var vector = await retriever.SearchAsync("the the the PAY-1043", SearchMode.Vector, 2, Token);
        var hybrid = await retriever.SearchAsync("the the the PAY-1043", SearchMode.Hybrid, 2, Token);

        Assert.DoesNotContain(vector.Hits, h => h.Chunk.DocumentId == "exact");
        Assert.Contains(hybrid.Hits, h => h.Chunk.DocumentId == "exact");
        Assert.Equal(vector.TopSimilarity, hybrid.TopSimilarity);
    }

    [Fact]
    public async Task All_terms_needs_every_word_and_any_term_needs_one()
    {
        var (ingestor, anyTerm, options, generator) = Create();
        await ingestor.IngestAsync(new("a", "The gateway retries requests."), Token);
        var allOptions = new RagOptions
        {
            Collection = options.Collection,
            Embedding = options.Embedding,
            Retrieval = { FullTextMatch = FullTextMatch.AllTerms },
        };
        var allTerms = new Retriever(postgres.Store, new TextEmbedder(generator, allOptions), allOptions);

        Assert.Single((await anyTerm.SearchAsync("gateway timeout", SearchMode.FullText, 5, Token)).Hits);
        Assert.Empty((await allTerms.SearchAsync("gateway timeout", SearchMode.FullText, 5, Token)).Hits);
        Assert.Single((await allTerms.SearchAsync("gateway retry", SearchMode.FullText, 5, Token)).Hits);
    }

    [Theory]
    [InlineData("the of and")]
    [InlineData("'); DROP TABLE rag_chunks; --")]
    [InlineData("a & | ! <-> (b:*")]
    [InlineData("\\ ' \" %_")]
    [InlineData("it's a 'quoted & strange' | term")]
    public async Task Hostile_or_empty_query_text_is_only_text(string query)
    {
        var (ingestor, retriever, _, _) = Create();
        await ingestor.IngestAsync(new("a", "Some ordinary content."), Token);

        await retriever.SearchAsync(query, SearchMode.Hybrid, 5, Token);

        Assert.Single((await retriever.SearchAsync("ordinary", SearchMode.FullText, 5, Token)).Hits);
    }

    [Fact]
    public async Task Search_does_not_cross_collections()
    {
        var (first, _, _, _) = Create();
        var (_, retriever, _, _) = Create();
        await first.IngestAsync(new("a", "Some ordinary content."), Token);

        var result = await retriever.SearchAsync("ordinary content", SearchMode.Hybrid, 5, Token);

        Assert.Empty(result.Hits);
        Assert.Null(result.TopSimilarity);
    }

    [Fact]
    public async Task Unchanged_document_is_not_embedded_again()
    {
        var (ingestor, _, _, generator) = Create();
        var document = new MarkdownDocument("a", "Some ordinary content.");

        var first = await ingestor.IngestAsync(document, Token);
        var second = await ingestor.IngestAsync(document, Token);

        Assert.Equal([IngestStatus.Stored, IngestStatus.Unchanged], [first.Status, second.Status]);
        Assert.Equal(1, generator.EmbeddedCount);
    }

    [Fact]
    public async Task Changed_chunk_size_causes_a_new_ingest()
    {
        var (ingestor, _, options, _) = Create();
        var document = new MarkdownDocument("a", "One two three four five six.\n\nSeven eight nine ten eleven twelve.");
        await ingestor.IngestAsync(document, Token);
        options.Chunking.MaxWords = 10;

        Assert.Equal(new IngestResult(IngestStatus.Stored, 2), await ingestor.IngestAsync(document, Token));
    }

    [Fact]
    public async Task Shorter_version_leaves_no_old_chunks()
    {
        var (ingestor, retriever, _, _) = Create();
        var longText = string.Join("\n\n", Enumerable.Range(0, 4).Select(i => $"Obsolete paragraph {i} {string.Join(' ', Enumerable.Repeat("word", 15))}"));
        await ingestor.IngestAsync(new("a", longText), Token);

        await ingestor.IngestAsync(new("a", "Fresh text."), Token);

        Assert.Empty((await retriever.SearchAsync("obsolete", SearchMode.FullText, 10, Token)).Hits);
        Assert.Single((await retriever.SearchAsync("anything", SearchMode.Vector, 10, Token)).Hits);
    }

    [Fact]
    public async Task Concurrent_ingests_of_one_document_end_with_one_complete_version()
    {
        var (ingestor, retriever, _, _) = Create();
        string Version(int v) => string.Join("\n\n", Enumerable.Range(0, 3).Select(i => $"version{v} {string.Join(' ', Enumerable.Repeat("word", 15))}"));

        await Task.WhenAll(Enumerable.Range(0, 8).Select(v => ingestor.IngestAsync(new("a", Version(v)), Token)));

        var hits = (await retriever.SearchAsync("word", SearchMode.FullText, 50, Token)).Hits;
        Assert.Equal(3, hits.Count);
        Assert.Single(hits.Select(h => h.Chunk.Text.Split(' ')[0]).Distinct());
    }

    [Fact]
    public async Task Small_collection_is_found_through_the_vector_index_behind_many_closer_rows()
    {
        // The index returns nearest rows of all collections and filters afterwards.
        // 300 closer rows exceed ef_search, so without iterative scanning this search comes back empty.
        var large = Guid.NewGuid().ToString();
        var small = Guid.NewGuid().ToString();
        await postgres.Store.ReplaceDocumentAsync(large, "d", "f", Rows("d", 300, 1f, 0.001f), Token);
        await postgres.Store.ReplaceDocumentAsync(small, "d", "f", Rows("d", 3, 0.2f, 1f), Token);

        var connection = new NpgsqlConnectionStringBuilder(postgres.ConnectionString)
        {
            Options = "-c enable_seqscan=off -c enable_bitmapscan=off -c enable_sort=off",
        };
        await using var indexed = PgVectorStore.CreateDataSource(connection.ConnectionString);
        var query = new float[PostgresFixture.Dimensions];
        query[0] = 1;

        Assert.Contains("ix_rag_chunks_embedding", await ExplainAsync(indexed, small, query), StringComparison.Ordinal);
        Assert.Equal(3, (await new PgVectorStore(indexed).VectorSearchAsync(small, query, 3, Token)).Count);

        static (Chunk, ReadOnlyMemory<float>)[] Rows(string document, int count, float x, float y) =>
            [.. Enumerable.Range(0, count).Select(i =>
            {
                var vector = new float[PostgresFixture.Dimensions];
                vector[0] = x;
                vector[1 + (i % 200)] = y;
                return (new Chunk(document, i, "h", $"row {i}"), (ReadOnlyMemory<float>)vector);
            })];
    }

    [Fact]
    public async Task Different_dimensions_are_refused_with_an_explanation()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => postgres.Store.InitializeAsync(PostgresFixture.Dimensions + 1, Token));

        Assert.Contains("re-ingest", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Schema_creation_can_run_concurrently() =>
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => postgres.Store.InitializeAsync(PostgresFixture.Dimensions, Token)));

    private static async Task<string> ExplainAsync(NpgsqlDataSource source, string collection, float[] query)
    {
        await using var command = source.CreateCommand(
            "EXPLAIN SELECT chunk_index FROM rag_chunks WHERE collection = $1 ORDER BY embedding <=> $2 LIMIT 3");
        command.Parameters.Add(new() { Value = collection });
        command.Parameters.Add(new() { Value = new Pgvector.Vector(query) });
        await using var reader = await command.ExecuteReaderAsync(Token);
        var plan = new List<string>();
        while (await reader.ReadAsync(Token))
        {
            plan.Add(reader.GetString(0));
        }

        return string.Join('\n', plan);
    }
}
