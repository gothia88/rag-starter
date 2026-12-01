namespace RagStarter.Web.Services;

public sealed record DocumentDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeInBytes,
    string Status,
    int ChunkCount,
    DateTime UploadedAt,
    DateTime? ProcessedAt,
    string? FailureReason);

public sealed record CitationDto(
    Guid DocumentId,
    string FileName,
    int ChunkIndex,
    string Text,
    double Score);

public sealed record ChatEventDto(
    string Kind,
    string? Text,
    IReadOnlyList<CitationDto>? Citations,
    Guid? ConversationId);

public sealed record ChatRequestDto(Guid? ConversationId, string Question, int? TopK = 5);

public sealed record ConversationMessageDto(string Role, string Content, string? Citations, DateTime CreatedAt);

public sealed record ConversationDto(
    Guid Id,
    string Title,
    DateTime CreatedAt,
    IReadOnlyList<ConversationMessageDto> Messages);
