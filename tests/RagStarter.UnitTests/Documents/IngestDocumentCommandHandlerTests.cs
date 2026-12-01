using RagStarter.Application.Abstractions.Documents;
using RagStarter.Application.Documents.Ingest;
using RagStarter.Domain.Documents;
using RagStarter.Infrastructure.Ai.Deterministic;
using RagStarter.Infrastructure.Database;
using RagStarter.Infrastructure.Documents;
using RagStarter.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace RagStarter.UnitTests.Documents;

public class IngestDocumentCommandHandlerTests
{
    [Fact]
    public async Task Handle_ValidTextFile_PersistsChunksWithEmbeddings()
    {
        await using ApplicationDbContext context = TestDbContextFactory.Create();

        var handler = CreateHandler(context, "notes.txt", "Refunds are processed within five business days. Contact support for exceptions.");

        using var stream = new MemoryStream("ignored"u8.ToArray());

        Result<Guid> result = await handler.Handle(
            new IngestDocumentCommand("notes.txt", "text/plain", 42, stream),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();

        Document? document = await context.Documents
            .Include(d => d.Chunks)
            .SingleAsync(d => d.Id == result.Value);

        document.Status.ShouldBe(DocumentStatus.Ready);
        document.ChunkCount.ShouldBe(document.Chunks.Count);
        document.Chunks.ShouldNotBeEmpty();
        document.Chunks.ShouldAllBe(chunk => chunk.Embedding.Length == 64);
    }

    [Fact]
    public async Task Handle_UnsupportedFileType_Fails()
    {
        await using ApplicationDbContext context = TestDbContextFactory.Create();

        // The extractor only understands .txt, so a .png upload must be rejected.
        var handler = CreateHandler(context, "notes.txt", "whatever");

        using var stream = new MemoryStream();

        Result<Guid> result = await handler.Handle(
            new IngestDocumentCommand("photo.png", "image/png", 10, stream),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Documents.UnsupportedFileType");
    }

    [Fact]
    public async Task Handle_DuplicateFileName_ReturnsConflict()
    {
        await using ApplicationDbContext context = TestDbContextFactory.Create();

        var handler = CreateHandler(context, "notes.txt", "Some readable content about vector search.");

        using (var first = new MemoryStream())
        {
            await handler.Handle(new IngestDocumentCommand("notes.txt", "text/plain", 10, first), CancellationToken.None);
        }

        using var second = new MemoryStream();

        Result<Guid> result = await handler.Handle(
            new IngestDocumentCommand("notes.txt", "text/plain", 10, second),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Documents.AlreadyExists");
    }

    private static IngestDocumentCommandHandler CreateHandler(
        ApplicationDbContext context,
        string fileName,
        string text) =>
        new(
            context,
            new StubTextExtractor(fileName, text),
            new ParagraphTextChunker(),
            new DeterministicEmbeddingGenerator(64),
            new FixedDateTimeProvider());

    private sealed class StubTextExtractor(string supportedFileName, string text) : IDocumentTextExtractor
    {
        public bool CanHandle(string fileName) =>
            string.Equals(fileName, supportedFileName, StringComparison.OrdinalIgnoreCase);

        public Task<string> ExtractAsync(Stream content, string fileName, CancellationToken cancellationToken = default) =>
            Task.FromResult(text);
    }

    private sealed class FixedDateTimeProvider : IDateTimeProvider
    {
        public DateTime UtcNow => new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    }
}
