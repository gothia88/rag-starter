using RagStarter.Application.Abstractions.Messaging;

namespace RagStarter.Application.Documents.Ingest;

public sealed record IngestDocumentCommand(
    string FileName,
    string ContentType,
    long SizeInBytes,
    Stream Content) : ICommand<Guid>;
