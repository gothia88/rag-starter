using Microsoft.Extensions.AI;

namespace RagStarter.Infrastructure.Ai.Deterministic;

/// <summary>
/// A dependency-free chat client used by tests and by <c>AI:Provider=Deterministic</c>.
/// It answers from the retrieved context so the full RAG pipeline (ingestion,
/// retrieval, streaming, citations, persistence) can be demonstrated and tested
/// without downloading a model.
/// </summary>
internal sealed class DeterministicChatClient : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, BuildAnswer(messages))));

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        string answer = BuildAnswer(messages);

        foreach (string word in answer.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new ChatResponseUpdate(ChatRole.Assistant, word + " ");
            await Task.Yield();
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private static string BuildAnswer(IEnumerable<ChatMessage> messages)
    {
        List<ChatMessage> all = [.. messages];

        string? context = all
            .Where(m => m.Role == ChatRole.System)
            .Select(m => m.Text)
            .FirstOrDefault(text => text?.StartsWith("CONTEXT:", StringComparison.Ordinal) == true);

        string question = all.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? string.Empty;

        if (context is null)
        {
            return "(deterministic provider) No context was retrieved, so I cannot ground an answer. " +
                   "Upload a document first. Question received: \"" + question + "\"";
        }

        int blocks = context.Split('\n').Count(line => line.StartsWith('['));

        string firstBlock = context
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Skip(1)
            .FirstOrDefault() ?? string.Empty;

        string preview = firstBlock.Length > 400 ? firstBlock[..400] + "..." : firstBlock;

        return $"(deterministic provider) I found {blocks} relevant context block(s) for \"{question}\". " +
               $"The most relevant passage is: {preview} [1]";
    }
}
