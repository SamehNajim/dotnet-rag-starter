using Npgsql;
using Pgvector;
using Pgvector.Npgsql;

namespace RagStarter;

/// <summary>Stores chunks in PostgreSQL. Vectors and full-text data share a row, so one transaction covers both.</summary>
public sealed class PgVectorStore(NpgsqlDataSource dataSource)
{
    // Arbitrary constant that serialises concurrent schema creation.
    private const long SchemaLockKey = 7_261_940_551;

    public static NpgsqlDataSource CreateDataSource(string connectionString)
    {
        var builder = new NpgsqlDataSourceBuilder(connectionString);
        builder.UseVector();
        return builder.Build();
    }

    public async Task InitializeAsync(int dimensions, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dimensions);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            await using (var advisoryLock = new NpgsqlCommand("SELECT pg_advisory_xact_lock($1)", connection, transaction))
            {
                advisoryLock.Parameters.Add(new() { Value = SchemaLockKey });
                await advisoryLock.ExecuteNonQueryAsync(cancellationToken);
            }

            // DDL cannot take parameters. The only interpolated value is an integer.
            await using (var ddl = new NpgsqlCommand(
                $"""
                CREATE EXTENSION IF NOT EXISTS vector;

                CREATE TABLE IF NOT EXISTS rag_documents (
                    collection  text        NOT NULL,
                    document_id text        NOT NULL,
                    fingerprint text        NOT NULL,
                    updated_at  timestamptz NOT NULL DEFAULT now(),
                    PRIMARY KEY (collection, document_id)
                );

                CREATE TABLE IF NOT EXISTS rag_chunks (
                    collection    text    NOT NULL,
                    document_id   text    NOT NULL,
                    chunk_index   integer NOT NULL,
                    heading       text    NOT NULL,
                    content       text    NOT NULL,
                    embedding     vector({dimensions}) NOT NULL,
                    search_vector tsvector GENERATED ALWAYS AS (
                        setweight(to_tsvector('english', heading), 'A') ||
                        setweight(to_tsvector('english', content), 'B')) STORED,
                    PRIMARY KEY (collection, document_id, chunk_index),
                    FOREIGN KEY (collection, document_id)
                        REFERENCES rag_documents (collection, document_id) ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS ix_rag_chunks_search_vector ON rag_chunks USING gin (search_vector);
                CREATE INDEX IF NOT EXISTS ix_rag_chunks_embedding ON rag_chunks USING hnsw (embedding vector_cosine_ops);
                """,
                connection,
                transaction))
            {
                await ddl.ExecuteNonQueryAsync(cancellationToken);
            }

            // IF NOT EXISTS keeps an old column as it is, so a changed setting has to be detected here.
            await using var check = new NpgsqlCommand(
                "SELECT atttypmod FROM pg_attribute WHERE attrelid = 'rag_chunks'::regclass AND attname = 'embedding'",
                connection,
                transaction);
            var actual = (int)(await check.ExecuteScalarAsync(cancellationToken))!;
            if (actual != dimensions)
            {
                throw new InvalidOperationException(
                    $"rag_chunks stores {actual}-dimensional vectors but {dimensions} are configured. " +
                    "Changing the embedding model needs a new table and a full re-ingest.");
            }

            await transaction.CommitAsync(cancellationToken);
        }

        // Npgsql caches the type catalogue; the vector type may have been created a moment ago.
        await dataSource.ReloadTypesAsync(cancellationToken);
    }

    public async Task<string?> GetFingerprintAsync(
        string collection, string documentId, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(
            "SELECT fingerprint FROM rag_documents WHERE collection = $1 AND document_id = $2");
        command.Parameters.Add(new() { Value = collection });
        command.Parameters.Add(new() { Value = documentId });
        return (string?)await command.ExecuteScalarAsync(cancellationToken);
    }

    /// <summary>Replaces all chunks of a document. Readers see the old version or the new one, never a mixture.</summary>
    public async Task ReplaceDocumentAsync(
        string collection,
        string documentId,
        string fingerprint,
        IReadOnlyList<(Chunk Chunk, ReadOnlyMemory<float> Embedding)> chunks,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chunks);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);

        // First, because the row lock makes concurrent writers of the same document queue up.
        batch.BatchCommands.Add(new(
            """
            INSERT INTO rag_documents (collection, document_id, fingerprint) VALUES ($1, $2, $3)
            ON CONFLICT (collection, document_id)
            DO UPDATE SET fingerprint = EXCLUDED.fingerprint, updated_at = now()
            """)
        {
            Parameters = { new() { Value = collection }, new() { Value = documentId }, new() { Value = fingerprint } },
        });
        batch.BatchCommands.Add(new("DELETE FROM rag_chunks WHERE collection = $1 AND document_id = $2")
        {
            Parameters = { new() { Value = collection }, new() { Value = documentId } },
        });

        foreach (var (chunk, embedding) in chunks)
        {
            batch.BatchCommands.Add(new(
                """
                INSERT INTO rag_chunks (collection, document_id, chunk_index, heading, content, embedding)
                VALUES ($1, $2, $3, $4, $5, $6)
                """)
            {
                Parameters =
                {
                    new() { Value = collection },
                    new() { Value = documentId },
                    new() { Value = chunk.Index },
                    new() { Value = chunk.Heading },
                    new() { Value = chunk.Text },
                    new() { Value = new Vector(embedding) },
                },
            });
        }

        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> DeleteDocumentAsync(
        string collection, string documentId, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(
            "DELETE FROM rag_documents WHERE collection = $1 AND document_id = $2");
        command.Parameters.Add(new() { Value = collection });
        command.Parameters.Add(new() { Value = documentId });
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task DeleteCollectionAsync(string collection, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand("DELETE FROM rag_documents WHERE collection = $1");
        command.Parameters.Add(new() { Value = collection });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Returns the nearest chunks; the score is cosine similarity.</summary>
    public async Task<IReadOnlyList<SearchHit>> VectorSearchAsync(
        string collection, ReadOnlyMemory<float> query, int limit, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        // An unprepared batch is one implicit transaction, so these settings end with it.
        // HNSW applies the WHERE clause after the index scan: without iterative scanning, a small
        // collection in a large table can come back with too few rows, or none.
        await using var batch = new NpgsqlBatch(connection);
        batch.BatchCommands.Add(new(
            """
            SELECT set_config('hnsw.iterative_scan', 'strict_order', true),
                   set_config('hnsw.ef_search', $1, true)
            """)
        {
            Parameters = { new() { Value = Math.Clamp(limit * 2, 40, 1000).ToString() } },
        });

        // The inner ORDER BY has the only form the index supports; ties are ordered outside it.
        batch.BatchCommands.Add(new(
            """
            SELECT document_id, chunk_index, heading, content, 1 - distance AS score
            FROM (
                SELECT document_id, chunk_index, heading, content, embedding <=> $2 AS distance
                FROM rag_chunks
                WHERE collection = $1
                ORDER BY embedding <=> $2
                LIMIT $3
            ) AS nearest
            ORDER BY distance, document_id, chunk_index
            """)
        {
            Parameters =
            {
                new() { Value = collection },
                new() { Value = new Vector(query) },
                new() { Value = limit },
            },
        });

        await using var reader = await batch.ExecuteReaderAsync(cancellationToken);
        await reader.NextResultAsync(cancellationToken);
        return await ReadHitsAsync(reader, cancellationToken);
    }

    /// <summary>Returns chunks matching the query terms; the score is ts_rank, which is not BM25.</summary>
    public async Task<IReadOnlyList<SearchHit>> FullTextSearchAsync(
        string collection, string query, FullTextMatch match, int limit, CancellationToken cancellationToken = default)
    {
        // plainto_tsquery treats the input as plain words, so operators typed by a user have no effect.
        // It joins the terms with AND; the replacement of its own output turns that into OR.
        await using var command = dataSource.CreateCommand(
            """
            WITH q AS (
                SELECT CASE WHEN $3
                    THEN replace(plainto_tsquery('english', $2)::text, ' & ', ' | ')::tsquery
                    ELSE plainto_tsquery('english', $2)
                END AS terms
            )
            SELECT document_id, chunk_index, heading, content, ts_rank(search_vector, q.terms, 1)::float8 AS score
            FROM rag_chunks, q
            WHERE collection = $1 AND search_vector @@ q.terms
            ORDER BY score DESC, document_id, chunk_index
            LIMIT $4
            """);
        command.Parameters.Add(new() { Value = collection });
        command.Parameters.Add(new() { Value = query });
        command.Parameters.Add(new() { Value = match == FullTextMatch.AnyTerm });
        command.Parameters.Add(new() { Value = limit });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadHitsAsync(reader, cancellationToken);
    }

    private static async Task<IReadOnlyList<SearchHit>> ReadHitsAsync(
        NpgsqlDataReader reader, CancellationToken cancellationToken)
    {
        var hits = new List<SearchHit>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var chunk = new Chunk(reader.GetString(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3));
            hits.Add(new SearchHit(chunk, reader.GetDouble(4)));
        }

        return hits;
    }
}
