# RagStarter — .NET 10 RAG starter

A production-shaped **Retrieval-Augmented Generation** starter: upload documents,
ask questions, get streamed answers with citations.

Runs **entirely locally** — no Azure subscription, no API keys, no Docker required.
One OpenAI-compatible client talks to Ollama, Foundry Local, LM Studio or vLLM, and
a deterministic offline provider keeps tests fast and hermetic.

---

## Stack

| Concern | Choice |
|---|---|
| Runtime | **.NET 10** (ASP.NET Core minimal APIs + Blazor Interactive Server) |
| Architecture | Clean Architecture, vertical slices, `Result`/`Error` → RFC 7807 |
| AI abstraction | **`Microsoft.Extensions.AI` 11.0.1** — `IChatClient`, `IEmbeddingGenerator` |
| Model provider | Any OpenAI-compatible endpoint (**Ollama** by default) |
| Storage | **EF Core 10 + SQLite** (zero setup) with real migrations |
| Vector search | Exact cosine similarity over stored embeddings (swap point documented) |
| Streaming | **Server-Sent Events** + `System.Net.ServerSentEvents.SseParser` |
| Document parsing | text/markdown/csv/json + **PDF** (PdfPig) |
| Validation | FluentValidation decorator |
| Observability | Serilog + OpenTelemetry (incl. GenAI traces from `UseOpenTelemetry()`) |
| Tests | xUnit + Shouldly + NetArchTest + `WebApplicationFactory` |

---

## Quick start

```bash
# 1. a local model (pick one)
ollama pull llama3.2
ollama pull nomic-embed-text

# 2. run the API
dotnet run --project src/Api          # http://localhost:5080  (Scalar: /scalar/v1)

# 3. run the UI
dotnet run --project src/Web          # http://localhost:5081
```

Then open http://localhost:5081, go to **Documents**, upload a file, and ask a question.

### No model installed?

```bash
AI__Provider=Deterministic dotnet run --project src/Api
```

The deterministic provider produces real streaming answers grounded in the
retrieved context, using a bag-of-words embedding generator. Great for demos and CI;
it is also what the integration tests use.

### Using Foundry Local / LM Studio instead

Only configuration changes:

```jsonc
"AI": {
  "Provider": "OpenAICompatible",
  "Endpoint": "http://localhost:5273/v1",   // Foundry Local; LM Studio: :1234/v1
  "ChatModel": "phi-4-mini",
  "EmbeddingModel": "text-embedding-3-small",
  "EmbeddingDimensions": 1536
}
```

---

## Configuration

| Key | Default | Purpose |
|---|---|---|
| `AI:Provider` | `OpenAICompatible` | `OpenAICompatible` or `Deterministic` |
| `AI:Endpoint` | `http://localhost:11434/v1` | Ollama, Foundry Local, LM Studio, vLLM, … |
| `AI:ApiKey` | `local` | Sent as a bearer token; local servers ignore it |
| `AI:ChatModel` | `llama3.2` | Chat model name |
| `AI:EmbeddingModel` | `nomic-embed-text` | Embedding model name |
| `AI:EmbeddingDimensions` | `768` | Must match the embedding model |
| `AI:Temperature` / `AI:MaxOutputTokens` | `0.2` / `1024` | Generation settings |
| `ConnectionStrings:Database` | `Data Source=rag.db` | SQLite database file |

> Azure OpenAI works through its OpenAI-compatible `v1` endpoint (base URL +
> Entra ID token). Anything that speaks the OpenAI API works without code changes.

---

## Endpoints

| Method | Route | Description |
|---|---|---|
| `POST` | `/api/documents` | Upload + index a file (`multipart/form-data`, field `file`) |
| `GET` | `/api/documents` | List documents with chunk counts and status |
| `DELETE` | `/api/documents/{id}` | Remove a document and its chunks |
| `POST` | `/api/chat/stream` | Ask a question → **SSE** stream of events |
| `GET` | `/api/chat/conversations/{id}` | Replay a stored conversation with citations |
| `GET` | `/health` | Liveness + database check |

### Streaming protocol

```
data: {"kind":"Citations","citations":[{"fileName":"policy.md","chunkIndex":1,"score":0.87,...}]}
data: {"kind":"Delta","text":"Refunds are "}
data: {"kind":"Delta","text":"processed within "}
data: {"kind":"Delta","text":"five business days [1]."}
data: {"kind":"Completed","conversationId":"..."}
data: {"kind":"Error","text":"..."}          ← only on failure
```

---

## How the pipeline works

```
Upload
  └─ FileTextExtractor        txt/md/csv/json (+ PDF via PdfPig)
  └─ ParagraphTextChunker     ~1200 chars, ~200 chars overlap
  └─ IEmbeddingGenerator      batched embeddings (one call per document)
  └─ EF Core / SQLite         document + chunks + vectors committed together

Ask
  └─ Conversation + user turn persisted first (honest transcript on failure)
  └─ IDocumentRetriever       embed question → cosine top-K over stored chunks
  └─ RagPrompt                system rules + numbered CONTEXT blocks
  └─ IChatClient              streaming completion (provider-agnostic)
  └─ assistant turn persisted with citations as JSON
```

Citations are emitted **before** the first token so the UI can render sources
while the answer streams.

---

## Project layout

```
src/
  SharedKernel/      Result/Error, Entity, IDateTimeProvider
  Domain/            Document, DocumentChunk, Conversation, ConversationMessage
  Application/       abstractions + vertical slices
                     Documents/{Ingest,List,Delete}, Chat/{Ask,GetConversation}
  Infrastructure/    AI registration, extractors, chunker, retriever, EF Core + SQLite
                     Database/Migrations  ← real migration, applied on startup
  Api/               minimal APIs, SSE endpoint, observability
  Web/               Blazor Interactive Server chat + documents UI
tests/
  RagStarter.UnitTests          chunker, retriever math, prompt, handlers
  RagStarter.ArchitectureTests  layer boundaries + "no provider SDK in Application"
  RagStarter.IntegrationTests   upload → ask → streamed answer, end to end
```

Dependencies point inward: `Web → Api → Infrastructure → Application → Domain → SharedKernel`,
and `Application` only ever sees `IChatClient`.

---

## Tests

```bash
dotnet test                 # 24 tests, no Docker, no model, no network
```

Coverage includes the full HTTP flow (`upload → retrieve → stream → persist`) using
the deterministic provider and a throwaway SQLite file.

---

## Migrations

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> \
  --project src/Infrastructure --startup-project src/Api \
  --output-dir Database/Migrations
```

The API applies pending migrations at startup; in a multi-instance deployment move
that to a migration job.

---

## Going to production — the checklist

1. **Swap the retriever.** `SqliteDocumentRetriever` scores every chunk in memory —
   perfect for thousands of chunks, wrong for millions. Replace `IDocumentRetriever`
   with pgvector, Qdrant or Azure AI Search
   (`Microsoft.SemanticKernel.Connectors.*` / `Microsoft.Extensions.VectorData`).
   Nothing else changes.
2. **Hybrid search + reranking.** Pure vector search misses exact identifiers;
   combine keyword + vector and rerank the top ~50.
3. **Auth.** Endpoints are open. Add your identity provider, then rate-limit per user
   (model calls are the expensive part).
4. **Evaluations in CI.** Groundedness/relevance evaluators from
   `Microsoft.Extensions.AI.Evaluation`, run against a golden question set.
5. **Guardrails.** Treat retrieved text and model output as untrusted input; add
   Content Safety / prompt-shield and validate anything that triggers an action.
6. **Cost & limits.** `.UseDistributedCache()` for repeated questions,
   `.UseRateLimiter()`, and watch the token metrics emitted by `UseOpenTelemetry()`.
7. **Secrets.** Nothing sensitive ships here, but never commit real endpoints/keys —
   use user-secrets locally and a secret store in production.

---

## Notes

- Answers are only as good as the chunks. Tune `ParagraphTextChunker` constants per
  corpus before tuning the prompt.
- The sample has no auth by design — it is a starter, not a finished service.
- `data/` and `*.db` are git-ignored; delete `rag.db` to reset.
