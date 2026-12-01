using RagStarter.Application.Abstractions.Data;
using RagStarter.Application.Abstractions.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;

namespace RagStarter.Infrastructure.Documents;

/// <summary>
/// Retrieval over the embeddings stored in SQLite.
///
/// This scores every chunk in memory (exact cosine similarity), which is perfectly
/// fine for a starter or a few thousand chunks and keeps the sample dependency-free.
/// For production, replace this class with a vector-store-backed implementation of
/// <see cref="IDocumentRetriever"/> (pgvector, Qdrant, Azure AI Search,
/// Microsoft.Extensions.VectorData connectors) — nothing else has to change.
/// </summary>
internal sealed class SqliteDocumentRetriever(
    IApplicationDbContext context,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator) : IDocumentRetriever
{
    public async Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(
        string query,
        int topK,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query) || topK <= 0)
        {
            return [];
        }

        GeneratedEmbeddings<Embedding<float>> generated = await embeddingGenerator.GenerateAsync(
            [query],
            cancellationToken: cancellationToken);

        float[] queryVector = generated[0].Vector.ToArray();

        var chunks = await context.DocumentChunks
            .AsNoTracking()
            .Select(chunk => new
            {
                chunk.DocumentId,
                FileName = chunk.Document!.FileName,
                chunk.Index,
                chunk.Text,
                chunk.Embedding,
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. chunks
                .Select(chunk => new RetrievedChunk(
                    chunk.DocumentId,
                    chunk.FileName,
                    chunk.Index,
                    chunk.Text,
                    VectorMath.CosineSimilarity(queryVector, chunk.Embedding)))
                .Where(chunk => chunk.Score > 0)
                .OrderByDescending(chunk => chunk.Score)
                .Take(topK)
        ];
    }
}
