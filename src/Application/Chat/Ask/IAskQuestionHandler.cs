namespace RagStarter.Application.Chat.Ask;

/// <summary>
/// Streaming use case. A dedicated interface (instead of the generic command
/// handler) because the result is an <see cref="IAsyncEnumerable{T}"/> of events,
/// not a single <c>Result</c>.
/// </summary>
public interface IAskQuestionHandler
{
    IAsyncEnumerable<ChatStreamEvent> StreamAsync(
        AskQuestionRequest request,
        CancellationToken cancellationToken = default);
}
