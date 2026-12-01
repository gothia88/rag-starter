using RagStarter.Application.Abstractions.Data;
using RagStarter.Application.Abstractions.Messaging;
using RagStarter.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace RagStarter.Application.Documents.List;

internal sealed class ListDocumentsQueryHandler(IApplicationDbContext context)
    : IQueryHandler<ListDocumentsQuery, IReadOnlyList<DocumentResponse>>
{
    public async Task<Result<IReadOnlyList<DocumentResponse>>> Handle(
        ListDocumentsQuery query,
        CancellationToken cancellationToken)
    {
        List<DocumentResponse> documents = await context.Documents
            .OrderByDescending(d => d.UploadedAt)
            .Select(d => new DocumentResponse(
                d.Id,
                d.FileName,
                d.ContentType,
                d.SizeInBytes,
                d.Status,
                d.ChunkCount,
                d.UploadedAt,
                d.ProcessedAt,
                d.FailureReason))
            .ToListAsync(cancellationToken);

        return documents;
    }
}
