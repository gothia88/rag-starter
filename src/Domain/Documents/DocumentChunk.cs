namespace RagStarter.Domain.Documents;

/// <summary>
/// A retrievable slice of a document together with its embedding vector.
/// Kept intentionally close to the EF model so the retriever can be swapped for a
/// dedicated vector store (pgvector, Qdrant, Azure AI Search...) later.
/// </summary>
public sealed class DocumentChunk
{
    public Guid Id { get; set; }

    public Guid DocumentId { get; set; }

    public int Index { get; set; }

    public string Text { get; set; } = string.Empty;

    public int TokenCount { get; set; }

    public float[] Embedding { get; set; } = [];

    public Document? Document { get; set; }
}
