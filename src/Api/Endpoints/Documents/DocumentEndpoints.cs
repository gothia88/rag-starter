using RagStarter.Api.Infrastructure;
using RagStarter.Application.Abstractions.Messaging;
using RagStarter.Application.Documents.Delete;
using RagStarter.Application.Documents.Ingest;
using RagStarter.Application.Documents.List;
using RagStarter.SharedKernel;

namespace RagStarter.Api.Endpoints.Documents;

public static class DocumentEndpoints
{
    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/documents").WithTags("Documents");

        // POST /api/documents  (multipart/form-data, field name: "file")
        group.MapPost("/", async (
            IFormFile file,
            ICommandHandler<IngestDocumentCommand, Guid> handler,
            CancellationToken cancellationToken) =>
        {
            await using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            buffer.Position = 0;

            var command = new IngestDocumentCommand(
                file.FileName,
                string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
                file.Length,
                buffer);

            Result<Guid> result = await handler.Handle(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/api/documents/{id}", new { id }),
                CustomResults.Problem);
        })
        .DisableAntiforgery()
        .WithName("IngestDocument")
        .WithSummary("Upload and index a document (extract → chunk → embed → store).");

        group.MapGet("/", async (
            IQueryHandler<ListDocumentsQuery, IReadOnlyList<DocumentResponse>> handler,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<DocumentResponse>> result = await handler
                .Handle(new ListDocumentsQuery(), cancellationToken);

            return result.Match(Results.Ok, CustomResults.Problem);
        })
        .WithName("ListDocuments");

        group.MapDelete("/{documentId:guid}", async (
            Guid documentId,
            ICommandHandler<DeleteDocumentCommand> handler,
            CancellationToken cancellationToken) =>
        {
            Result result = await handler
                .Handle(new DeleteDocumentCommand(documentId), cancellationToken);

            return result.Match(() => Results.NoContent(), CustomResults.Problem);
        })
        .WithName("DeleteDocument");

        return app;
    }
}
