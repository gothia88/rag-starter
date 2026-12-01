using RagStarter.SharedKernel;

namespace RagStarter.Domain.Documents;

/// <summary>
/// An uploaded source document. Its text is split into <see cref="DocumentChunk"/>s
/// which carry the embeddings used for retrieval.
/// </summary>
public sealed class Document : Entity
{
    public Guid Id { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/octet-stream";

    public long SizeInBytes { get; set; }

    public DocumentStatus Status { get; set; } = DocumentStatus.Pending;

    public int ChunkCount { get; set; }

    public string? FailureReason { get; set; }

    public DateTime UploadedAt { get; set; }

    public DateTime? ProcessedAt { get; set; }

    public ICollection<DocumentChunk> Chunks { get; set; } = [];
}
