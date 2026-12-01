# RagStarter — Programmer's Guide

> Part of a five-project .NET 10 starter suite: **MicroserviceStarter**, **RagStarter**, **BlockchainStarter**, **McpStarter**, **TunnelStarter**.
> This copy is self-contained (project chapter first, shared conventions after) so it travels with the repository.

**Path:** `D:\RagStarter` · **Type:** retrieval-augmented chat over your documents ·
**Ports:** API `:5080`, UI `:5081` · **Infra:** none (SQLite; Ollama optional)

Use it when the product is *"ask questions about our content"*: support assistants,
internal knowledge search, document Q&A. Runs fully offline.

---

## 1. Solution map

```
src/
  SharedKernel/     Result/Error, Entity, IDateTimeProvider
  Domain/           Document (status, chunk count), DocumentChunk (Text, Embedding, TokenCount),
                    Conversation + ConversationMessage (citations JSON), errors
  Application/      Documents/{Ingest,List,Delete}
                    Chat/{Ask,GetConversation}
                    Abstractions: IDocumentTextExtractor, ITextChunker, IDocumentRetriever,
                                  IApplicationDbContext
  Infrastructure/   Ai (Microsoft.Extensions.AI 11.0.1: IChatClient + IEmbeddingGenerator,
                        OpenAI-compatible provider, Deterministic provider for tests)
                    Documents (FileTextExtractor + PdfPig, ParagraphTextChunker,
                               SqliteDocumentRetriever, VectorMath)
                    Database (EF Core 10 + SQLite, InitialCreate migration)
  Api/              /api/documents, /api/chat/stream (SSE), Scalar
  Web/              Blazor Interactive Server: Chat.razor, Documents.razor
```

**Dependency flow:** `Web → Api → Infrastructure → Application → Domain → SharedKernel`.

The important rule, enforced by an architecture test: **`Application` must never
reference a provider SDK** (`OpenAI`, `Azure.AI.OpenAI`, `OllamaSharp`). It only sees
`IChatClient`.

---

## 2. The two pipelines

### Ingestion — `POST /api/documents`

```
IFormFile → IngestDocumentCommand (file buffered to MemoryStream)
  ├─ FileTextExtractor      .txt .md .csv .json .log (+ .pdf via PdfPig)
  ├─ ParagraphTextChunker   ~1200 chars, ~200 char overlap
  ├─ IEmbeddingGenerator    ONE batched call for all chunks
  └─ EF Core/SQLite         Document(status=Ready, ChunkCount) + N DocumentChunk
```

Guard rails already implemented: extension allow-list, 20 MB limit, empty-content
rejection, duplicate-filename conflict.

### Asking — `POST /api/chat/stream`

```
AskQuestionHandler
  ├─ get/create Conversation, persist the USER turn first   ← survives model failure
  ├─ IDocumentRetriever → embed question → cosine top-K over stored chunks
  ├─ RagPrompt   system rules + numbered CONTEXT blocks [1] [2] …
  ├─ IChatClient streaming completion
  └─ persist ASSISTANT turn + citations (JSON)
```

The SSE contract (`ChatStreamEvent`):

```
data: {"kind":"Citations","citations":[...],"conversationId":"..."}
data: {"kind":"Delta","text":"Refunds are "}
data: {"kind":"Delta","text":"processed within "}
data: {"kind":"Completed","conversationId":"..."}
data: {"kind":"Error","text":"..."}
```

Citations are emitted **before** the first token so the UI can render sources while
the answer streams.

---

## 3. Configuration

| Key | Default | Notes |
|---|---|---|
| `AI:Provider` | `OpenAICompatible` | or `Deterministic` (offline/tests) |
| `AI:Endpoint` | `http://localhost:11434/v1` | Ollama; Foundry Local `:5273/v1`; LM Studio `:1234/v1` |
| `AI:ApiKey` | `local` | local servers ignore it |
| `AI:ChatModel` | `llama3.2` | |
| `AI:EmbeddingModel` | `nomic-embed-text` | |
| `AI:EmbeddingDimensions` | `768` | must match the embedding model |
| `AI:Temperature` / `AI:MaxOutputTokens` | `0.2` / `1024` | |
| `ConnectionStrings:Database` | `Data Source=rag.db` | delete the file to reset |

Options are read **lazily** (`AiOptions` is resolved from DI, not captured at
registration). That is deliberate: it is what lets `WebApplicationFactory` override the
provider in integration tests.

---

## 4. Run

```powershell
cd D:\RagStarter

# model (once)
ollama pull llama3.2
ollama pull nomic-embed-text

& 'D:\dotnet\dotnet.exe' run --project src/Api    # :5080, Scalar at /scalar/v1
& 'D:\dotnet\dotnet.exe' run --project src/Web    # :5081
```

**No model?** Use the deterministic provider — real retrieval, real streaming,
deterministic vectors:

```powershell
$env:AI__Provider='Deterministic'
& 'D:\dotnet\dotnet.exe' run --project src/Api
```

Migrations are applied automatically on startup.

---

## 5. Extending it

**Add a file type** → extend `FileTextExtractor.CanHandle` + `ExtractAsync`
(e.g. `DocumentFormat.OpenXml` for `.docx`).

**Tune chunking** → `ParagraphTextChunker.MaxCharacters` / `OverlapCharacters`.
This is the highest-leverage knob for answer quality — change it before touching prompts.

**Change the prompt** → `Application/Chat/Ask/RagPrompt.cs` (single source of truth,
unit-tested).

**Swap the vector store** → implement `IDocumentRetriever`. Nothing else changes:

```csharp
internal sealed class PgVectorDocumentRetriever(...) : IDocumentRetriever
{
    public Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(string query, int topK, CancellationToken ct)
        => // SELECT ... ORDER BY embedding <=> $1 LIMIT $2
}
```

**Change provider** → configuration only; the code path is identical.

**Add a chat feature** (e.g. regenerate, feedback) → new slice under
`Application/Chat/<UseCase>/`; for streaming use the `IAskQuestionHandler` pattern.

---

## 6. Tests

```powershell
& 'D:\dotnet\dotnet.exe' test          # 24 tests, no Docker, no model, no network
```

- **Architecture (5):** layering + "no provider SDK in Application".
- **Unit (16):** chunker boundaries/overlap, cosine similarity, prompt formatting,
  ingest handler (success/unsupported/duplicate), ask handler (citations → deltas →
  completed, empty question, unknown conversation).
- **Integration (3):** real HTTP upload → retrieve → SSE stream → persisted answer.

> When asserting on SSE in tests, **reassemble the `Delta` frames** — the answer is
> streamed word by word, so a phrase never appears contiguously in the raw body.

---

## 7. Known limits / next steps

1. **Only the deterministic provider has been executed end-to-end** on this machine.
   The OpenAI-compatible path compiles and shares the same `IChatClient`, but nobody has
   asked a real local model a question yet. Do that first.
2. **Retrieval is exact cosine over every chunk in SQLite** (`O(n)` per query).
   Fine for thousands of chunks; replace `IDocumentRetriever` for production.
3. **No hybrid search, no reranking.** Add keyword + vector fusion and a reranker before
   expecting good answers on large or identifier-heavy corpora.
4. **No auth, no rate limiting, no per-user quotas.** Model calls are the expensive part.
5. **No evaluation harness.** Wire `Microsoft.Extensions.AI.Evaluation` (groundedness,
   relevance) against a golden question set in CI.
6. **PDF extraction is text-layer only** — scanned PDFs need OCR.
7. **Vectors live in SQLite, not `Microsoft.Extensions.VectorData`.** A deliberate
   trade-off so uploads survive restarts without extra infrastructure.

---

## 8. The shared architecture

All four use the same five layers and the same dependency rule:

```
Web / Api  →  Infrastructure  →  Application  →  Domain  →  SharedKernel
```

Dependencies **only** point inward. This is not a suggestion: each project has an
architecture test that fails the build if someone violates it.

### What lives where

| Layer | Contains | Must NOT contain |
|---|---|---|
| `SharedKernel` | `Result`, `Error`, `ValidationError`, `Entity`, `IDateTimeProvider` | anything else |
| `Domain` | entities, value objects, domain errors, pure algorithms, domain events | EF Core, HTTP, DI, logging |
| `Application` | use cases (vertical slices), abstractions (`I*`), validators, decorators | EF Core queries against provider types, HTTP, SDKs |
| `Infrastructure` | EF Core `DbContext`, external clients, provider SDKs, background services | business rules |
| `Api` / `Web` | endpoints, DI wiring, middleware, UI | business rules |

### The `Result` pattern (read this first)

No exceptions for expected failures. Every use case returns `Result` or `Result<T>`:

```csharp
Result<Product> result = await handler.Handle(command, cancellationToken);

if (result.IsFailure)
{
    // result.Error.Code / .Description / .Type
}

var product = result.Value; // throws if the result is a failure
```

`Error.Type` maps directly to HTTP in `CustomResults.Problem`:

| `ErrorType` | HTTP |
|---|---|
| `Validation`, `Problem` | 400 |
| `NotFound` | 404 |
| `Conflict` | 409 |
| `Failure` | 500 |

`ValidationError` additionally serialises to a problem-details `errors` array.

### Vertical slices, not layers-in-folders

Every use case is one folder:

```
Application/Products/Create/
    CreateProductCommand.cs          ← the request (record)
    CreateProductCommandHandler.cs   ← the logic
    CreateProductCommandValidator.cs ← FluentValidation rules
```

Handlers are **auto-registered by Scrutor** — you never edit `DependencyInjection.cs`
when adding a use case. Every handler is wrapped, in order, with:

1. `ValidationDecorator` — runs validators, short-circuits into a `ValidationError`
2. `LoggingDecorator` — logs start/finish and failures

Registrations use `TryDecorate` (not `Decorate`) so an interface with **zero**
implementations does not crash startup at design time.

---

## 9. Shared conventions

| Topic | Convention |
|---|---|
| Use case naming | `<Verb><Noun>Command` / `<Verb><Noun>Query` |
| Handler visibility | `internal sealed class` + `InternalsVisibleTo` the test projects |
| Validation | FluentValidation in a separate `Validator` class, never in the handler |
| Errors | static `XxxErrors` class returning `Error.Xxx(...)` with a stable code like `Products.NotFound` |
| Time | inject `IDateTimeProvider`, never call `DateTime.UtcNow` directly |
| Endpoints | one `MapXxxEndpoints` static class per area, called from `Program.cs` |
| HTTP errors | `result.Match(Results.Ok, CustomResults.Problem)` — never hand-roll responses |
| Tests | one folder per concern: `UnitTests`, `ArchitectureTests`, `IntegrationTests` |

---

## 10. Toolchain: build it correctly

The machine has **.NET SDK 8.0.203 on `PATH`**, which cannot target `net10.0`.
The working SDK is installed at `D:\dotnet` (10.0.403).

Set these for every shell session:

```powershell
$env:DOTNET_ROOT='D:\dotnet'
$env:DOTNET_CLI_HOME='D:\dotnet-cli-home'
$env:NUGET_PACKAGES='D:\nuget-packages'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$env:TMP='D:\dotnet-tmp'; $env:TEMP='D:\dotnet-tmp'
```

Then always invoke the explicit binary:

```powershell
& 'D:\dotnet\dotnet.exe' build <project>.slnx
& 'D:\dotnet\dotnet.exe' test <project>.slnx
& 'D:\dotnet\dotnet.exe' run --project src/Api
```

**EF Core tooling:** the globally installed `dotnet-ef` is **7.0.5** and cannot touch
EF Core 10 projects. RagStarter and BlockchainStarter ship a local manifest
(`dotnet-tools.json`) pinning `dotnet-ef` 10.0.9:

```powershell
& 'D:\dotnet\dotnet.exe' tool restore
& 'D:\dotnet\dotnet.exe' tool run dotnet-ef migrations add <Name> `
    --project src/Infrastructure --startup-project src/Api --output-dir Database/Migrations
```

**Packages:** all four use Central Package Management (`Directory.Packages.props`).
Add a version there once, then reference it by name only. Never put a version in a
`.csproj`.

---

## 11. Recipe: add a new feature (works in all four)

1. **Domain** — add the entity + a `XxxErrors` class (+ a domain event if other code cares).
2. **Infrastructure** — add `IEntityTypeConfiguration<T>` in `Database/Configurations`
   (or `Database/XxxConfiguration.cs` in MicroserviceStarter).
3. **Application** — create `Application/<Area>/<UseCase>/` with request, handler and
   validator. No DI edits: Scrutor finds it.
4. **Api** — add the endpoint to `Endpoints/<Area>Endpoints.cs` and confirm
   `Map<Area>Endpoints()` is called in `Program.cs`.
5. **Migration** — `dotnet-ef migrations add <Name>` (see above). RagStarter and
   BlockchainStarter apply migrations on startup.
6. **Tests** — unit test for the handler + validator, integration test for the HTTP
   round-trip. The architecture tests need no changes and will catch layering mistakes.
7. **Docs** — update `requests.http` and the project `README.md`.

> Rule of thumb: if you find yourself editing `DependencyInjection.cs` for a normal
> use case, something is off — only new *infrastructure* belongs there.

---

## 12. Gotchas we already hit (save yourself the debugging)

| # | Symptom | Cause / fix |
|---|---|---|
| 1 | `NETSDK1045: does not support net10.0` | You used the system `dotnet` 8.0.203. Use `D:\dotnet\dotnet.exe`. |
| 2 | `NU1605: detected package downgrade` | A transitive package needs a newer `Microsoft.Extensions.*`. Bump the pin in `Directory.Packages.props`. |
| 3 | `Could not find registered services for ICommandHandler<TCommand>` at `dotnet ef` time | Scrutor `Decorate` throws when an interface has zero implementations. Use `TryDecorate`. |
| 4 | Integration tests silently use the wrong provider/connection | Config read at registration time is too early for `WebApplicationFactory`. Read config **inside** the factory lambda. |
| 5 | Hashes change after saving to SQLite | SQLite returns `DateTimeKind.Unspecified`; `"O"` format then drops the `Z`. Normalize with `DateTime.SpecifyKind(x, DateTimeKind.Utc)`. |
| 6 | `Block #0 Hash or Proof-of-Work is invalid` after reload | Same as #5, or transaction order lost. Persist an explicit `PositionInBlock` and sort by it. |
| 7 | SSE test fails on a phrase that is clearly present | Tokens stream separately; parse the `data:` frames and concatenate `Delta` texts. |
| 8 | `HybridCache` throws when a cached factory returns `null` | It does not cache nulls. Catch `InvalidOperationException` and return `default`. |
| 9 | Health check for RabbitMQ won't compile | `AspNetCore.HealthChecks.Rabbitmq` 9.x takes a connection factory, and RabbitMQ.Client 7 is async (`CreateConnectionAsync`). |
| 10 | `AddRabbitMQ`/versioning build errors | MassTransit 9 and `Asp.Versioning` 10 changed APIs (`Asp.Versioning.Builder`). Copy the working calls from the project. |

---

