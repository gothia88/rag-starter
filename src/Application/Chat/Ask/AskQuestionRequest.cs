namespace RagStarter.Application.Chat.Ask;

public sealed record Citation(
    Guid DocumentId,
    string FileName,
    int ChunkIndex,
    string Text,
    double Score);

public enum ChatStreamEventKind
{
    Citations = 0,
    Delta = 1,
    Completed = 2,
    Error = 3,
}

/// <summary>
/// One item of the streaming chat protocol. Rendered by the API as Server-Sent
/// Events and consumed by the Blazor UI.
/// </summary>
public sealed record ChatStreamEvent(
    ChatStreamEventKind Kind,
    string? Text = null,
    IReadOnlyList<Citation>? Citations = null,
    Guid? ConversationId = null);

public sealed record AskQuestionRequest(
    Guid? ConversationId,
    string Question,
    int TopK = 5);
