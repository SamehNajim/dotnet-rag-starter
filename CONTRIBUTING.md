# Contributing

## Before opening a pull request

```bash
dotnet build
dotnet test --project tests/RagStarter.UnitTests
dotnet test --project tests/RagStarter.IntegrationTests
```

The integration tests need Docker. They do not need Ollama. Warnings are errors.

## Changes that affect retrieval

A change to chunking, embedding, search, fusion or a default value needs a new evaluation run:

```bash
docker compose up -d --wait
dotnet run --project eval/RagStarter.Eval
```

Commit the files it writes to `eval/results/`, and describe the difference in the pull request,
including when the result got worse or did not change. Keep earlier result files: a run on another
date or model gets its own name.

Write new questions before you look at how the current code answers them. Do not edit a question or a
label because a method fails on it, unless the label is wrong; in that case, say so in the pull request.

## Code

- SQL values are always parameters. The vector dimension in the DDL is the only exception, and it is an integer.
- A new storage behaviour gets a test against real PostgreSQL. There is no in-memory substitute.
- Comments explain why, not what.
