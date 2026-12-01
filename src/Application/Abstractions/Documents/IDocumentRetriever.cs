namespace RagStarter.Application.Abstractions.Documents;

public sealed record RetrievedChunk(
    Guid DocumentId,
    string FileName,
    int ChunkIndex,
    string Text,
    double Score);

/// <summary>
/// The single seam between retrieval and storage. The starter ships an EF Core /
/// SQLite implementation that scores embeddings in memory; swap this for a
/// pgvector, Qdrant or Azure AI Search implementation in production without
/// touching the chat pipeline.
/// </summary>
public interface IDocumentRetriever
{
    Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(
        string query,
        int topK,
        CancellationToken cancellationToken = default);
}
