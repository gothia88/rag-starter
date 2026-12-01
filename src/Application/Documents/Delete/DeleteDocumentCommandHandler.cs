using RagStarter.Application.Abstractions.Data;
using RagStarter.Application.Abstractions.Messaging;
using RagStarter.Domain.Documents;
using RagStarter.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace RagStarter.Application.Documents.Delete;

internal sealed class DeleteDocumentCommandHandler(IApplicationDbContext context)
    : ICommandHandler<DeleteDocumentCommand>
{
    public async Task<Result> Handle(DeleteDocumentCommand command, CancellationToken cancellationToken)
    {
        Document? document = await context.Documents
            .SingleOrDefaultAsync(d => d.Id == command.DocumentId, cancellationToken);

        if (document is null)
        {
            return Result.Failure(DocumentErrors.NotFound(command.DocumentId));
        }

        context.Documents.Remove(document);

        // Chunks are deleted by the cascade configured in the DbContext.
        await context.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
