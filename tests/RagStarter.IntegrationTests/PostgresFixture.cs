using Npgsql;
using RagStarter.IntegrationTests;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(PostgresFixture))]

namespace RagStarter.IntegrationTests;

/// <summary>One container for the whole test run. Tests stay apart by using their own collection.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const int Dimensions = 256;

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("pgvector/pgvector:0.8.6-pg16").Build();

    public string ConnectionString => _container.GetConnectionString();

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public PgVectorStore Store { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        await WaitForHostConnectionAsync();
        DataSource = PgVectorStore.CreateDataSource(ConnectionString);
        Store = new PgVectorStore(DataSource);
        await Store.InitializeAsync(Dimensions);
    }

    public async ValueTask DisposeAsync()
    {
        if (DataSource is not null)
        {
            await DataSource.DisposeAsync();
        }

        await _container.DisposeAsync();
    }

    /// <summary>
    /// The container's readiness check runs inside the container. On Docker Desktop the published port can
    /// start accepting connections later, so wait until a query from the host succeeds.
    /// </summary>
    private async Task WaitForHostConnectionAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        while (true)
        {
            try
            {
                await using var connection = new NpgsqlConnection(ConnectionString);
                await connection.OpenAsync(timeout.Token);
                await using var command = new NpgsqlCommand("SELECT 1", connection);
                await command.ExecuteScalarAsync(timeout.Token);
                return;
            }
            catch (NpgsqlException) when (!timeout.IsCancellationRequested)
            {
                await Task.Delay(250, timeout.Token);
            }
        }
    }
}
