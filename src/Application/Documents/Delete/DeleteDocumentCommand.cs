using RagStarter.Application.Abstractions.Messaging;

namespace RagStarter.Application.Documents.Delete;

public sealed record DeleteDocumentCommand(Guid DocumentId) : ICommand;
