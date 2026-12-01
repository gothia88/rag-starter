using System.Text;

namespace RagStarter.Application.Chat.Ask;

/// <summary>
/// Prompt construction for retrieval-augmented generation. Keeping it in one place
/// makes prompt changes reviewable and testable.
/// </summary>
public static class RagPrompt
{
    public const string SystemPrompt = """
        You are a helpful assistant that answers questions using ONLY the context below.

        Rules:
        - Ground every claim in the numbered context blocks and cite them inline, like [1] or [2, 3].
        - If the context does not contain the answer, say so plainly and suggest what the user could upload.
          Never invent facts, numbers or file names.
        - Be concise: short paragraphs or bullet points, no filler.
        - Answer in the same language as the question.
        """;

    public static string BuildContext(IReadOnlyList<Citation> citations)
    {
        var builder = new StringBuilder("CONTEXT:\n\n");

        for (int i = 0; i < citations.Count; i++)
        {
            Citation citation = citations[i];

            builder
                .Append('[').Append(i + 1).Append("] ")
                .Append(citation.FileName)
                .Append(" (chunk ").Append(citation.ChunkIndex + 1).Append(')')
                .Append('\n')
                .Append(citation.Text.Trim())
                .Append("\n\n");
        }

        return builder.ToString();
    }
}
