# 1. Retrieval defaults

- Status: accepted
- Date: 2026-12-29
- Data: [`eval/results/2026-12-29-nomic-embed-text.md`](../../eval/results/2026-12-29-nomic-embed-text.md)

## Context

The starter needs defaults for the search method, term matching, chunk size and refusal threshold. Common advice is to
use hybrid search with rank fusion. We measured it instead of assuming it.

## Decision

| Setting | Default | Evidence |
| --- | --- | --- |
| Search | Hybrid, all terms must match | nDCG@10 equal to vector search at 40 words, 0.025 higher at 120 words |
| Chunk size | 40 words | Recall within 200 words: 1.000, against 0.900 for 120 words |
| Similarity threshold | 0.55 | Highest tested value that refused none of the 40 answerable questions |
| Task prefixes | On | No measurable effect; the model's documentation asks for them |

## How strong this evidence is

Hybrid over plain vector search is a judgement, not a measured win. The gain at 120 words comes from a single question
("Which service listens on 7102?"), and at 40 words there is none. We keep the full-text part because it costs one more
query and because embeddings may handle identifiers less well in a larger corpus. That second reason is untested.

The defaults were chosen on the same questions that are reported. Expect somewhat lower numbers on new questions.

## Alternatives

- **Vector search only.** Simpler, and equally supported by the data. Set `Rag:Retrieval:DefaultMode` to `Vector`.
- **Hybrid with any-term matching.** Worse than vector search at 40 words (-0.080 nDCG@10, 95% interval -0.152 to
  -0.012). At 120 words the difference (-0.029) cannot be distinguished from zero.
- **A higher threshold.** 0.65 refuses 7 of 10 unanswerable questions, but also 7 of 40 answerable ones.
- **Weighted fusion, BM25 or a reranking model.** Not measured. Each might change the result for hybrid search.

## Consequences

- Chunks of 40 words suit short handbook pages. Measure again before using them for long documents.
- Most unanswerable questions pass the similarity gate, so refusing them depends on the chat model.
