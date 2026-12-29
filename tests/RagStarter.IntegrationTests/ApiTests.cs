using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using RagStarter.TestSupport;

namespace RagStarter.IntegrationTests;

public sealed class ApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly ScriptedChatClient _chat = new("Backups are kept for 35 days [backups#0].");
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _factory = CreateFactory(new HashingEmbeddingGenerator(PostgresFixture.Dimensions));
        _client = _factory.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Ingested_document_can_be_searched_answered_and_deleted()
    {
        Assert.Equal(HttpStatusCode.OK, (await PutAsync("backups", "# Backups\n\nBackups are kept for 35 days.")).StatusCode);

        var search = await PostAsync("/search", new { query = "backups kept", mode = "FullText" });
        Assert.Equal("backups#0", search.GetProperty("hits")[0].GetProperty("chunk").GetProperty("id").GetString());

        var answer = await PostAsync("/answers", new { question = "backups are kept for how many days" });
        Assert.Equal("Answered", answer.GetProperty("outcome").GetString());
        Assert.Equal("Backups are kept for 35 days.", answer.GetProperty("citations")[0].GetProperty("text").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/documents/backups", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync("/documents/backups", Token)).StatusCode);
        Assert.Empty((await PostAsync("/search", new { query = "backups" })).GetProperty("hits").EnumerateArray());
    }

    [Fact]
    public async Task Unrelated_question_is_refused_without_calling_the_model()
    {
        await PutAsync("backups", "# Backups\n\nBackups are kept for 35 days.");

        var answer = await PostAsync("/answers", new { question = "sourdough recipe" });

        Assert.Equal("NoRelevantContext", answer.GetProperty("outcome").GetString());
        Assert.Empty(_chat.Calls);
    }

    [Fact]
    public async Task Answer_citing_a_chunk_that_was_not_retrieved_is_withheld()
    {
        await PutAsync("backups", "# Backups\n\nBackups are kept for 35 days.");
        _chat.Reply = "They are kept for 90 days [retention-policy#4].";

        var answer = await PostAsync("/answers", new { question = "backups are kept for how many days" });

        Assert.Equal("RejectedCitations", answer.GetProperty("outcome").GetString());
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("text").ValueKind);
    }

    [Theory]
    [InlineData("/search", """{"query":" "}""")]
    [InlineData("/search", """{}""")]
    [InlineData("/search", """{"query":"x","limit":0}""")]
    [InlineData("/search", """{"query":"x","limit":51}""")]
    [InlineData("/search", """{"query":"x","mode":7}""")]
    [InlineData("/search", """{"query":"x","mode":"Magic"}""")]
    [InlineData("/search", "{\"query\":\"a\\u0000b\"}")]
    [InlineData("/answers", """{"question":""}""")]
    public async Task Invalid_request_is_a_400(string path, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync(path, content, Token)).StatusCode);
    }

    [Theory]
    [InlineData("Bad_Id", "text")]
    [InlineData("good-id", "# Only a heading")]
    [InlineData("good-id", "a\0b")]
    public async Task Invalid_document_is_a_400(string id, string markdown) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(id, markdown)).StatusCode);

    [Fact]
    public async Task Unreachable_model_provider_is_a_503_without_internal_details()
    {
        await using var factory = CreateFactory(new UnreachableEmbeddingGenerator());
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/search", new { query = "x", mode = "Vector" }, Token);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("secret-host", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    private WebApplicationFactory<Program> CreateFactory(IEmbeddingGenerator<string, Embedding<float>> generator) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Rag", postgres.ConnectionString);
            builder.UseSetting("Rag:Collection", Guid.NewGuid().ToString());
            builder.UseSetting("Rag:Embedding:Dimensions", PostgresFixture.Dimensions.ToString());

            // The hashing generator gives lower similarities than a real model.
            builder.UseSetting("Rag:Answer:MinSimilarity", "0.3");
            builder.ConfigureTestServices(services => services.AddSingleton(generator).AddSingleton<IChatClient>(_chat));
        });

    private async Task<HttpResponseMessage> PutAsync(string id, string markdown)
    {
        using var content = new StringContent(markdown, Encoding.UTF8, "text/markdown");
        return await _client.PutAsync($"/documents/{id}", content, Token);
    }

    private async Task<JsonElement> PostAsync(string path, object body)
    {
        using var response = await _client.PostAsJsonAsync(path, body, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    private sealed class UnreachableEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("No connection to secret-host:11434");

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
