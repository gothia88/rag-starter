namespace RagStarter.Application.Abstractions.Documents;

public sealed record TextChunk(string Text, int Index, int TokenCount);

/// <summary>
/// Splits extracted text into overlapping chunks small enough to embed and to fit
/// inside the model's context window.
/// </summary>
public interface ITextChunker
{
    IReadOnlyList<TextChunk> Chunk(string text);
}
