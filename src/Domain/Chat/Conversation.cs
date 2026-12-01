namespace RagStarter.Domain.Chat;

public sealed class Conversation
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public ICollection<ConversationMessage> Messages { get; set; } = [];
}

public sealed class ConversationMessage
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public MessageRole Role { get; set; }

    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// JSON-serialized citations for assistant messages, so a reloaded conversation
    /// still shows the sources an answer was grounded in.
    /// </summary>
    public string? Citations { get; set; }

    public DateTime CreatedAt { get; set; }

    public Conversation? Conversation { get; set; }
}
