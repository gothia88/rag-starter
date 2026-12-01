using System.Text.RegularExpressions;
using RagStarter.Application.Abstractions.Documents;

namespace RagStarter.Infrastructure.Documents;

/// <summary>
/// Paragraph-aware chunker with character overlap.
///
/// Chunking is the single biggest lever on RAG quality: too large and retrieval is
/// vague, too small and answers lose context. ~1200 characters with ~200 characters
/// of overlap is a sane default for prose; tune it per corpus.
/// </summary>
internal sealed partial class ParagraphTextChunker : ITextChunker
{
    public const int MaxCharacters = 1200;
    public const int OverlapCharacters = 200;

    public IReadOnlyList<TextChunk> Chunk(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        List<string> units = SplitIntoUnits(Normalize(text));
        var chunks = new List<string>();
        var current = new System.Text.StringBuilder();

        foreach (string unit in units)
        {
            if (current.Length > 0 && current.Length + unit.Length + 2 > MaxCharacters)
            {
                string finished = current.ToString().Trim();
                chunks.Add(finished);

                string overlap = TakeOverlap(finished);
                current.Clear();

                if (overlap.Length > 0)
                {
                    current.Append(overlap).Append("\n\n");
                }
            }

            if (current.Length > 0 && !current.ToString().EndsWith("\n\n", StringComparison.Ordinal))
            {
                current.Append("\n\n");
            }

            current.Append(unit);
        }

        if (current.Length > 0)
        {
            string finished = current.ToString().Trim();

            if (finished.Length > 0)
            {
                chunks.Add(finished);
            }
        }

        return [.. chunks.Select((chunk, index) => new TextChunk(chunk, index, CountWords(chunk)))];
    }

    private static string Normalize(string text) =>
        MultipleBlankLines().Replace(text.Replace("\r\n", "\n").Replace('\r', '\n'), "\n\n").Trim();

    private static List<string> SplitIntoUnits(string text)
    {
        var units = new List<string>();

        foreach (string paragraph in text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (paragraph.Length <= MaxCharacters)
            {
                units.Add(paragraph);
                continue;
            }

            // A single huge paragraph (e.g. minified JSON) is packed by words.
            var builder = new System.Text.StringBuilder();

            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (builder.Length > 0 && builder.Length + word.Length + 1 > MaxCharacters)
                {
                    units.Add(builder.ToString().Trim());
                    builder.Clear();
                }

                if (builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(word);
            }

            if (builder.Length > 0)
            {
                units.Add(builder.ToString().Trim());
            }
        }

        return units;
    }

    private static string TakeOverlap(string chunk)
    {
        if (chunk.Length <= OverlapCharacters)
        {
            return string.Empty;
        }

        string tail = chunk[^OverlapCharacters..];
        int firstSpace = tail.IndexOf(' ');

        return firstSpace > 0 ? tail[(firstSpace + 1)..] : tail;
    }

    private static int CountWords(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex MultipleBlankLines();
}
