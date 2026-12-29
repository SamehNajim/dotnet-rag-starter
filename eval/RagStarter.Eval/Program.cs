using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using OllamaSharp;
using RagStarter;
using RagStarter.Eval;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};
var token = cancellation.Token;

var evalDirectory = FindEvalDirectory();
var connectionString = Environment.GetEnvironmentVariable("RAG_CONNECTION")
    ?? "Host=127.0.0.1;Port=54329;Database=rag;Username=rag;Password=rag";
var ollamaEndpoint = new Uri(Environment.GetEnvironmentVariable("OLLAMA_ENDPOINT") ?? "http://localhost:11434");

// Exact search: the evaluation compares retrieval methods, not how well an index approximates them.
var connection = new NpgsqlConnectionStringBuilder(connectionString) { Options = "-c enable_indexscan=off" };
await using var dataSource = PgVectorStore.CreateDataSource(connection.ConnectionString);
var store = new PgVectorStore(dataSource);
var defaults = new RagOptions();
await store.InitializeAsync(defaults.Embedding.Dimensions, token);

using var http = new HttpClient { BaseAddress = ollamaEndpoint, Timeout = TimeSpan.FromMinutes(5) };
using var ollama = new OllamaApiClient(http, defaults.Embedding.Model);

var corpus = EvalData.LoadCorpus(Path.Combine(evalDirectory, "corpus"));
var questions = EvalData.LoadQuestions(Path.Combine(evalDirectory, "questions.json"));
using var generator = new MemoizingEmbeddingGenerator(ollama);
var run = new EvalRun(store, generator, corpus, questions);

Variant[] variants =
[
    new(40, UsePrefixes: true, Methods.All),
    new(120, UsePrefixes: true, Methods.All),
    new(40, UsePrefixes: false, Methods.UsingEmbeddings),
    new(120, UsePrefixes: false, Methods.UsingEmbeddings),
];

var results = new List<VariantResult>();
foreach (var variant in variants)
{
    Console.WriteLine($"Running: max {variant.MaxWords} words, prefixes {(variant.UsePrefixes ? "on" : "off")}");
    results.Add(await run.RunAsync(variant, token));
}

var settings = new RunSettings(
    DateOnly.FromDateTime(DateTime.UtcNow),
    defaults.Embedding.Model,
    await GetModelDigestAsync(defaults.Embedding.Model),
    (await http.GetFromJsonAsync<JsonElement>("api/version", token)).GetProperty("version").GetString()!,
    await QueryAsync("SELECT current_setting('server_version_num')::int / 10000 || '.' || current_setting('server_version_num')::int % 10000"),
    await QueryAsync("SELECT extversion FROM pg_extension WHERE extname = 'vector'"),
    corpus.Count,
    questions.Count(q => q.IsAnswerable),
    questions.Count(q => !q.IsAnswerable),
    defaults.Retrieval.CandidateCount,
    defaults.Retrieval.RrfK);

var report = Report.Write(settings, results);
var output = Path.Combine(evalDirectory, "results", $"{settings.Date:yyyy-MM-dd}-{settings.EmbeddingModel.Replace(':', '-')}");
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
var json = JsonSerializer.Serialize(
    new { settings, variants = results },
    new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true, NewLine = "\n" });
await File.WriteAllTextAsync(output + ".md", report, token);
await File.WriteAllTextAsync(output + ".json", json + "\n", token);

Console.WriteLine();
Console.WriteLine(report);
Console.WriteLine($"Saved {output}.md and .json");

async Task<string> QueryAsync(string sql)
{
    await using var command = dataSource.CreateCommand(sql);
    return (string)(await command.ExecuteScalarAsync(token))!;
}

async Task<string> GetModelDigestAsync(string model)
{
    var tags = await http.GetFromJsonAsync<JsonElement>("api/tags", token);
    var entry = tags.GetProperty("models").EnumerateArray()
        .First(m => m.GetProperty("name").GetString() is { } name && (name == model || name == model + ":latest"));
    return entry.GetProperty("digest").GetString()![..12];
}

static string FindEvalDirectory()
{
    // Works from the repository root and from the build output directory.
    foreach (var start in (string[])[Environment.CurrentDirectory, AppContext.BaseDirectory])
    {
        for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "eval");
            if (File.Exists(Path.Combine(candidate, "questions.json")))
            {
                return candidate;
            }
        }
    }

    throw new DirectoryNotFoundException("Run the evaluation from inside the repository.");
}
