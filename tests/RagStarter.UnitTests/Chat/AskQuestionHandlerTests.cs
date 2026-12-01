using RagStarter.Application.Chat.Ask;
using RagStarter.Application.Documents.Ingest;
using RagStarter.Domain.Chat;
using RagStarter.Domain.Documents;
using RagStarter.Infrastructure.Ai.Deterministic;
using RagStarter.Infrastructure.Database;
using RagStarter.Infrastructure.Documents;
using RagStarter.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace RagStarter.UnitTests.Chat;

public class AskQuestionHandlerTests
{
    [Fact]
    public async Task StreamAsync_GroundedQuestion_EmitsCitationsThenAnswerThenCompleted()
    {
        await using ApplicationDbContext context = TestDbContextFactory.Create();
        const int dimensions = 64;

        await SeedDocumentAsync(context, dimensions);

        IEmbeddingGenerator<string, Embedding<float>> embeddings = new DeterministicEmbeddingGenerator(dimensions);

        var handler = new AskQuestionHandler(
            context,
            new SqliteDocumentRetriever(context, embeddings),
            new DeterministicChatClient(),
            new FixedDateTimeProvider(),
            NullLogger<AskQuestionHandler>.Instance);

        var events = new List<ChatStreamEvent>();

        await foreach (ChatStreamEvent streamEvent in handler.StreamAsync(
            new AskQuestionRequest(null, "How long do refunds take?", 3)))
        {
            events.Add(streamEvent);
        }

        events.First().Kind.ShouldBe(ChatStreamEventKind.Citations);
        events.First().Citations.ShouldNotBeNull();
        events.First().Citations!.ShouldNotBeEmpty();

        string answer = string.Concat(events
            .Where(e => e.Kind == ChatStreamEventKind.Delta)
            .Select(e => e.Text));

        answer.ShouldNotBeNullOrWhiteSpace();
        answer.ShouldContain("deterministic provider");

        events.Last().Kind.ShouldBe(ChatStreamEventKind.Completed);
        events.Last().ConversationId.ShouldNotBeNull();

        ConversationMessage assistant = await context.ConversationMessages
            .SingleAsync(m => m.Role == MessageRole.Assistant);

        assistant.Content.ShouldBe(answer);
        assistant.Citations.ShouldNotBeNull();
    }

    [Fact]
    public async Task StreamAsync_EmptyQuestion_EmitsError()
    {
        await using ApplicationDbContext context = TestDbContextFactory.Create();

        var handler = new AskQuestionHandler(
            context,
            new SqliteDocumentRetriever(context, new DeterministicEmbeddingGenerator(8)),
            new DeterministicChatClient(),
            new FixedDateTimeProvider(),
            NullLogger<AskQuestionHandler>.Instance);

        var events = new List<ChatStreamEvent>();

        await foreach (ChatStreamEvent streamEvent in handler.StreamAsync(new AskQuestionRequest(null, "   ")))
        {
            events.Add(streamEvent);
        }

        events.ShouldHaveSingleItem().Kind.ShouldBe(ChatStreamEventKind.Error);
    }

    [Fact]
    public async Task StreamAsync_UnknownConversation_EmitsError()
    {
        await using ApplicationDbContext context = TestDbContextFactory.Create();

        var handler = new AskQuestionHandler(
            context,
            new SqliteDocumentRetriever(context, new DeterministicEmbeddingGenerator(8)),
            new DeterministicChatClient(),
            new FixedDateTimeProvider(),
            NullLogger<AskQuestionHandler>.Instance);

        var events = new List<ChatStreamEvent>();

        await foreach (ChatStreamEvent streamEvent in handler.StreamAsync(
            new AskQuestionRequest(Guid.NewGuid(), "Hello?")))
        {
            events.Add(streamEvent);
        }

        events.ShouldHaveSingleItem().Kind.ShouldBe(ChatStreamEventKind.Error);
    }

    private static async Task SeedDocumentAsync(ApplicationDbContext context, int dimensions)
    {
        var document = new Document
        {
            Id = Guid.NewGuid(),
            FileName = "policy.md",
            ContentType = "text/markdown",
            SizeInBytes = 120,
            Status = DocumentStatus.Ready,
            ChunkCount = 1,
            UploadedAt = DateTime.UtcNow,
        };

        var generator = new DeterministicEmbeddingGenerator(dimensions);
        var generated = await generator.GenerateAsync(["Refunds are processed within five business days."]);

        document.Chunks.Add(new DocumentChunk
        {
            Id = Guid.NewGuid(),
            DocumentId = document.Id,
            Index = 0,
            Text = "Refunds are processed within five business days.",
            TokenCount = 8,
            Embedding = generated[0].Vector.ToArray(),
        });

        context.Documents.Add(document);
        await context.SaveChangesAsync();
    }

    private sealed class FixedDateTimeProvider : IDateTimeProvider
    {
        public DateTime UtcNow => new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    }
}
