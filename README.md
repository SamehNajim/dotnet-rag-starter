# dotnet-rag-starter

Retrieval-augmented generation for .NET 10 with PostgreSQL and pgvector, where retrieval quality is measured.
Vector search, full-text search and hybrid search run against the same labelled questions, and the default
settings come from those results.

It ingests Markdown, answers questions with citations to the chunks it used, and refuses when it found
nothing relevant. An answer that cites a chunk that was not retrieved is withheld.

## What the measurements say

33 synthetic documents, 40 answerable questions, `nomic-embed-text`, chunks of at most 40 words:

| Method | Recall@5 | MRR@10 | nDCG@10 |
| --- | ---: | ---: | ---: |
| vector | 0.975 | 0.874 | 0.905 |
| full-text, all terms | 0.150 | 0.150 | 0.150 |
| full-text, any term | 0.675 | 0.605 | 0.631 |
| hybrid, all terms | 0.975 | 0.874 | 0.905 |
| hybrid, any term | 0.925 | 0.777 | 0.825 |

- Hybrid search did not beat vector search. With any-term matching it was worse: nDCG@10 fell by 0.080
  (95% interval 0.012 to 0.152).
- With all-terms matching, hybrid gave the same scores as vector search at 40 words. At 120 words it was
  better on one question out of 40, which is not enough to call a difference.
- The task prefixes that `nomic-embed-text` documents made no measurable difference.
- A similarity threshold is a weak way to detect unanswerable questions. The highest tested threshold that
  refused no answerable question caught 2 of 10 unanswerable ones.

**These numbers do not generalise.** The corpus is small and synthetic, and one author wrote both the documents
and the questions. Use the runner with your own documents. The
[full results](eval/results/2026-12-29-nomic-embed-text.md) include 120-word chunks, results by question type
and confidence intervals.

## Run it

You need the .NET 10 SDK, Docker, and [Ollama](https://ollama.com) with the models `nomic-embed-text` and
`llama3.2:3b`. The commands are for Bash; on Windows, Git Bash works.

```bash
docker compose up -d --wait
dotnet run --project src/RagStarter.Api
```

In a second terminal, ingest the sample handbook and ask a question:

```bash
for file in eval/corpus/*.md; do
  curl -sS -f -T "$file" -H "Content-Type: text/markdown" "http://localhost:5080/documents/$(basename "$file" .md)"
done

curl -sS http://localhost:5080/answers -H "Content-Type: application/json" \
  -d '{"question":"How long are backups of the orders database kept?"}'
```

A real response, formatted and with the ID list shortened:

```json
{
  "outcome": "Answered",
  "text": "Backups of the orders database are kept for 35 days. A monthly copy is kept for seven years for the tax authorities. [backup-orders-db#2]",
  "citations": [
    {
      "documentId": "backup-orders-db",
      "index": 2,
      "heading": "Backups: orders database > Retention",
      "text": "Backups of the orders database are kept for 35 days. A monthly copy is kept for seven years for the tax authorities.",
      "id": "backup-orders-db#2"
    }
  ],
  "retrievedIds": ["backup-orders-db#2", "backup-orders-db#1", "..."],
  "topSimilarity": 0.9195858514185605
}
```

Asking for a sourdough recipe returns `"outcome": "NoRelevantContext"` without calling the chat model.

| Endpoint | Purpose |
| --- | --- |
| `PUT /documents/{id}` | Store or replace a Markdown document (raw body) |
| `DELETE /documents/{id}` | Remove a document and its chunks |
| `POST /search` | `{"query", "mode": "Vector" \| "FullText" \| "Hybrid", "limit"}` |
| `POST /answers` | `{"question"}` |

## Measure it

```bash
docker compose up -d --wait
dotnet run --project eval/RagStarter.Eval
```

This writes a Markdown report and a JSON file with every ranking to `eval/results/`. It took about four and a half
minutes on a busy laptop without a GPU.

To use your own data, replace the files in `eval/corpus/` and `eval/questions.json`. Each question is labelled
with a quotation from the document that answers it, so the labels stay valid when the chunk size changes.

## Test it

```bash
dotnet build
dotnet test --project tests/RagStarter.UnitTests
dotnet test --project tests/RagStarter.IntegrationTests
```

The integration tests start PostgreSQL with Testcontainers. No test needs Ollama.

## Layout

| Path | Content |
| --- | --- |
| `src/RagStarter` | Chunking, embedding, storage, search, fusion, answers, citation check |
| `src/RagStarter.Api` | HTTP endpoints, input validation, error mapping |
| `eval/` | Corpus, labelled questions, metrics, runner, results |
| `tests/` | Unit and integration tests, with deterministic stand-ins for the models |
| [`docs/guide.md`](docs/guide.md) | How it works and why, for .NET engineers |
| [`docs/adr/`](docs/adr/0001-retrieval-defaults.md) | Why these retrieval defaults |

## Limits

- A valid citation does not prove that the answer is right. The guide shows
  [a real wrong answer and a real prompt injection](docs/guide.md#what-the-citation-check-cannot-see) that both passed.
- Only retrieval is measured. Answer quality was looked at by hand for seven questions.
- The API has no authentication, no rate limiting and no per-user document permissions.
- Only Markdown is supported, and full-text search is configured for English.
- Every chunk of a document is embedded inside the HTTP request. Large imports need a queue.

## License

[MIT](LICENSE)
