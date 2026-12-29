using System.Net.Sockets;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Npgsql;
using RagStarter;

const int MaxQueryLength = 1000;
const int MaxDocumentBytes = 1_000_000;
const int MaxResults = 50;

var builder = WebApplication.CreateBuilder(args);

var options = builder.Configuration.GetSection(RagOptions.SectionName).Get<RagOptions>() ?? new RagOptions();
var connectionString = builder.Configuration.GetConnectionString("Rag")
    ?? throw new InvalidOperationException("ConnectionStrings:Rag is not configured.");
var ollama = builder.Configuration.GetValue("Ollama:Endpoint", new Uri("http://localhost:11434"))!;

builder.Services.AddRag(connectionString, options).AddOllama(ollama);
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    // A dependency being down is a 503 the caller may retry. The details stay in the log.
    var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    var status = error switch
    {
        BadHttpRequestException badRequest => badRequest.StatusCode,
        HttpRequestException or SocketException or NpgsqlException { IsTransient: true }
            => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
    await Results.Problem(statusCode: status).ExecuteAsync(context);
}));

await app.Services.GetRequiredService<PgVectorStore>()
    .InitializeAsync(options.Embedding.Dimensions, app.Lifetime.ApplicationStopping);

app.MapPut("/documents/{id}", async (string id, HttpRequest request, DocumentIngestor ingestor, CancellationToken ct) =>
{
    if (!MarkdownDocument.IsValidId(id))
    {
        return Invalid("id", "Use 1 to 100 lowercase letters, digits or hyphens, starting with a letter or digit.");
    }

    using var reader = new StreamReader(request.Body);
    var markdown = await reader.ReadToEndAsync(ct);

    // PostgreSQL text cannot hold U+0000.
    if (markdown.Contains('\0', StringComparison.Ordinal))
    {
        return Invalid("body", "The document contains a null character.");
    }

    var result = await ingestor.IngestAsync(new MarkdownDocument(id, markdown), ct);
    return result.Status == IngestStatus.Empty
        ? Invalid("body", "The document has no text besides headings.")
        : Results.Ok(result);
}).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(MaxDocumentBytes));

app.MapDelete("/documents/{id}", async (string id, PgVectorStore store, CancellationToken ct) =>
    await store.DeleteDocumentAsync(options.Collection, id, ct) ? Results.NoContent() : Results.NotFound());

app.MapPost("/search", async (SearchRequest request, IRetriever retriever, CancellationToken ct) =>
{
    if (QueryError(request.Query) is { } error)
    {
        return Invalid("query", error);
    }

    if (request.Limit is < 1 or > MaxResults)
    {
        return Invalid("limit", $"Must be between 1 and {MaxResults}.");
    }

    var mode = request.Mode ?? options.Retrieval.DefaultMode;
    if (!Enum.IsDefined(mode))
    {
        return Invalid("mode", "Unknown search mode.");
    }

    return Results.Ok(await retriever.SearchAsync(request.Query!, mode, request.Limit ?? 5, ct));
});

app.MapPost("/answers", async (AnswerRequest request, AnswerService answers, CancellationToken ct) =>
    QueryError(request.Question) is { } error
        ? Invalid("question", error)
        : Results.Ok(await answers.AnswerAsync(request.Question!, ct)));

await app.RunAsync();

static string? QueryError(string? query) =>
    string.IsNullOrWhiteSpace(query) ? "Required."
    : query.Length > MaxQueryLength ? $"Must be at most {MaxQueryLength} characters."
    : query.Contains('\0', StringComparison.Ordinal) ? "Contains a null character."
    : null;

static IResult Invalid(string field, string message) =>
    Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

internal sealed record SearchRequest(string? Query, SearchMode? Mode, int? Limit);

internal sealed record AnswerRequest(string? Question);
