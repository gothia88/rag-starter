using RagStarter.Application.Abstractions.Data;
using RagStarter.Application.Abstractions.Documents;
using RagStarter.Application.Abstractions.Messaging;
using RagStarter.Domain.Documents;
using RagStarter.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;

namespace RagStarter.Application.Documents.Ingest;

/// <summary>
/// The whole ingestion pipeline: extract text → chunk → embed → persist.
///
/// Embedding is the slow part, so chunks are embedded in a single batched call
/// (providers return one request per batch, not per chunk).
/// </summary>
internal sealed class IngestDocumentCommandHandler(
    IApplicationDbContext context,
    IDocumentTextExtractor textExtractor,
    ITextChunker textChunker,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<IngestDocumentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(IngestDocumentCommand command, CancellationToken cancellationToken)
    {
        if (!textExtractor.CanHandle(command.FileName))
        {
            return Result.Failure<Guid>(DocumentErrors.UnsupportedFileType(command.FileName));
        }

        bool alreadyIngested = await context.Documents
            .AnyAsync(d => d.FileName == command.FileName, cancellationToken);

        if (alreadyIngested)
        {
            return Result.Failure<Guid>(DocumentErrors.AlreadyExists(command.FileName));
        }

        string text = await textExtractor.ExtractAsync(command.Content, command.FileName, cancellationToken);

        if (string.IsNullOrWhiteSpace(text))
        {
            return Result.Failure<Guid>(DocumentErrors.EmptyContent(command.FileName));
        }

        IReadOnlyList<TextChunk> chunks = textChunker.Chunk(text);

        if (chunks.Count == 0)
        {
            return Result.Failure<Guid>(DocumentErrors.EmptyContent(command.FileName));
        }

        GeneratedEmbeddings<Embedding<float>> embeddings = await embeddingGenerator.GenerateAsync(
            chunks.Select(chunk => chunk.Text),
            cancellationToken: cancellationToken);

        DateTime now = dateTimeProvider.UtcNow;

        var document = new Document
        {
            Id = Guid.NewGuid(),
            FileName = command.FileName,
            ContentType = command.ContentType,
            SizeInBytes = command.SizeInBytes,
            Status = DocumentStatus.Ready,
            ChunkCount = chunks.Count,
            UploadedAt = now,
            ProcessedAt = now,
        };

        var entities = new List<DocumentChunk>(chunks.Count);

        for (int i = 0; i < chunks.Count; i++)
        {
            entities.Add(new DocumentChunk
            {
                Id = Guid.NewGuid(),
                DocumentId = document.Id,
                Index = chunks[i].Index,
                Text = chunks[i].Text,
                TokenCount = chunks[i].TokenCount,
                Embedding = embeddings[i].Vector.ToArray(),
            });
        }

        context.Documents.Add(document);
        context.DocumentChunks.AddRange(entities);

        await context.SaveChangesAsync(cancellationToken);

        return document.Id;
    }
}
