using RagStarter.Infrastructure.Documents;
using Shouldly;
using Xunit;

namespace RagStarter.UnitTests.Documents;

public class ParagraphTextChunkerTests
{
    private readonly ParagraphTextChunker _chunker = new();

    [Fact]
    public void Chunk_EmptyText_ReturnsNoChunks()
    {
        _chunker.Chunk("   ").ShouldBeEmpty();
    }

    [Fact]
    public void Chunk_ShortText_ReturnsSingleChunk()
    {
        IReadOnlyList<RagStarter.Application.Abstractions.Documents.TextChunk> chunks =
            _chunker.Chunk("A short paragraph about the refund policy.");

        chunks.Count.ShouldBe(1);
        chunks[0].Index.ShouldBe(0);
        chunks[0].Text.ShouldContain("refund policy");
    }

    [Fact]
    public void Chunk_LongText_ProducesMultipleNumberedChunks()
    {
        string paragraph = string.Join(' ', Enumerable.Repeat("retrieval augmented generation grounds answers", 40));
        string text = string.Join("\n\n", Enumerable.Repeat(paragraph, 8));

        IReadOnlyList<RagStarter.Application.Abstractions.Documents.TextChunk> chunks = _chunker.Chunk(text);

        chunks.Count.ShouldBeGreaterThan(1);
        chunks.Select(chunk => chunk.Index).ShouldBe(Enumerable.Range(0, chunks.Count));
        chunks.ShouldAllBe(chunk => chunk.Text.Length <= ParagraphTextChunker.MaxCharacters + ParagraphTextChunker.OverlapCharacters + 8);
        chunks.ShouldAllBe(chunk => chunk.TokenCount > 0);
    }

    [Fact]
    public void Chunk_ConsecutiveChunks_Overlap()
    {
        string paragraph = string.Join(' ', Enumerable.Repeat("alpha bravo charlie delta echo foxtrot", 60));
        string text = string.Join("\n\n", Enumerable.Repeat(paragraph, 6));

        IReadOnlyList<RagStarter.Application.Abstractions.Documents.TextChunk> chunks = _chunker.Chunk(text);

        chunks.Count.ShouldBeGreaterThan(1);

        string endOfFirst = chunks[0].Text[^40..];
        string startOfSecond = chunks[1].Text[..200];

        startOfSecond.ShouldContain(endOfFirst.Split(' ')[^1]);
    }
}
