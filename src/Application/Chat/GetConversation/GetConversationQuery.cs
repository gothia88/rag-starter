using RagStarter.Application.Abstractions.Messaging;
using RagStarter.Domain.Chat;

namespace RagStarter.Application.Chat.GetConversation;

public sealed record GetConversationQuery(Guid ConversationId) : IQuery<ConversationResponse>;

public sealed record ConversationResponse(
    Guid Id,
    string Title,
    DateTime CreatedAt,
    IReadOnlyList<ConversationMessageResponse> Messages);

public sealed record ConversationMessageResponse(
    MessageRole Role,
    string Content,
    string? Citations,
    DateTime CreatedAt);
