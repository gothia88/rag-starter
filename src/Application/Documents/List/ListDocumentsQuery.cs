using RagStarter.Application.Abstractions.Messaging;
using RagStarter.Domain.Documents;

namespace RagStarter.Application.Documents.List;

public sealed record ListDocumentsQuery : IQuery<IReadOnlyList<DocumentResponse>>;

public sealed record DocumentResponse(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeInBytes,
    DocumentStatus Status,
    int ChunkCount,
    DateTime UploadedAt,
    DateTime? ProcessedAt,
    string? FailureReason);
