using RagStarter.SharedKernel;

namespace RagStarter.Domain.Chat;

public static class ConversationErrors
{
    public static Error NotFound(Guid conversationId) =>
        Error.NotFound("Conversations.NotFound", $"Conversation with Id = '{conversationId}' was not found.");

    public static Error EmptyQuestion() =>
        Error.Validation("Conversations.EmptyQuestion", "The question cannot be empty.");
}
