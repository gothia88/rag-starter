using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using RagStarter.Application.Abstractions.Data;
using RagStarter.Application.Abstractions.Documents;
using RagStarter.Domain.Chat;
using RagStarter.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace RagStarter.Application.Chat.Ask;

/// <summary>
/// RAG chat pipeline: persist the question → retrieve grounded context →
/// stream the answer from <see cref="IChatClient"/> → persist the answer with
/// its citations.
///
/// Note it depends on <see cref="IChatClient"/> (an abstraction), never on a
/// provider SDK, so tests run against a fake and the model can be swapped by
/// configuration alone.
/// </summary>
internal sealed class AskQuestionHandler(
    IApplicationDbContext context,
    IDocumentRetriever retriever,
    IChatClient chatClient,
    IDateTimeProvider dateTimeProvider,
    ILogger<AskQuestionHandler> logger) : IAskQuestionHandler
{
    private const int HistoryMessageCount = 8;

    public async IAsyncEnumerable<ChatStreamEvent> StreamAsync(
        AskQuestionRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Result<PreparedQuestion> preparedResult = await PrepareAsync(request, cancellationToken);

        if (preparedResult.IsFailure)
        {
            yield return new ChatStreamEvent(ChatStreamEventKind.Error, preparedResult.Error.Description);
            yield break;
        }

        PreparedQuestion prepared = preparedResult.Value;

        // Citations go first so the UI can render sources while the answer streams.
        yield return new ChatStreamEvent(
            ChatStreamEventKind.Citations,
            Citations: prepared.Citations,
            ConversationId: prepared.ConversationId);

        var answer = new StringBuilder();

        await using IAsyncEnumerator<ChatResponseUpdate> updates = chatClient
            .GetStreamingResponseAsync(prepared.Messages, cancellationToken: cancellationToken)
            .GetAsyncEnumerator(cancellationToken);

        while (true)
        {
            bool hasNext;
            string? failure = null;

            try
            {
                hasNext = await updates.MoveNextAsync();
            }
            catch (OperationCanceledException)
            {
                yield break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The chat completion failed for conversation {ConversationId}.",
                    prepared.ConversationId);
                failure = exception.Message;
                hasNext = false;
            }

            if (failure is not null)
            {
                yield return new ChatStreamEvent(ChatStreamEventKind.Error, $"The model call failed: {failure}");
                yield break;
            }

            if (!hasNext)
            {
                break;
            }

            string? text = updates.Current.Text;

            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            answer.Append(text);
            yield return new ChatStreamEvent(ChatStreamEventKind.Delta, text);
        }

        await SaveAnswerAsync(
            prepared.ConversationId,
            answer.ToString(),
            prepared.Citations,
            cancellationToken);

        yield return new ChatStreamEvent(
            ChatStreamEventKind.Completed,
            ConversationId: prepared.ConversationId);
    }

    private async Task<Result<PreparedQuestion>> PrepareAsync(
        AskQuestionRequest request,
        CancellationToken cancellationToken)
    {
        string question = request.Question?.Trim() ?? string.Empty;

        if (question.Length == 0)
        {
            return Result.Failure<PreparedQuestion>(ConversationErrors.EmptyQuestion());
        }

        DateTime now = dateTimeProvider.UtcNow;
        Conversation? conversation = null;

        if (request.ConversationId is Guid conversationId)
        {
            conversation = await context.Conversations
                .SingleOrDefaultAsync(c => c.Id == conversationId, cancellationToken);

            if (conversation is null)
            {
                return Result.Failure<PreparedQuestion>(ConversationErrors.NotFound(conversationId));
            }
        }

        List<ChatMessage> history = await LoadHistoryAsync(conversation, cancellationToken);

        if (conversation is null)
        {
            conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                Title = BuildTitle(question),
                CreatedAt = now,
            };

            context.Conversations.Add(conversation);
        }

        context.ConversationMessages.Add(new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            Role = MessageRole.User,
            Content = question,
            CreatedAt = now,
        });

        // Persist the user turn before calling the model, so a failed call still
        // leaves an honest transcript behind.
        await context.SaveChangesAsync(cancellationToken);

        int topK = Math.Clamp(request.TopK, 1, 20);

        IReadOnlyList<RetrievedChunk> retrieved = await retriever
            .RetrieveAsync(question, topK, cancellationToken);

        List<Citation> citations = [.. retrieved.Select(chunk => new Citation(
            chunk.DocumentId,
            chunk.FileName,
            chunk.ChunkIndex,
            chunk.Text,
            chunk.Score))];

        var messages = new List<ChatMessage>(history.Count + 3)
        {
            new(ChatRole.System, RagPrompt.SystemPrompt),
        };

        if (citations.Count > 0)
        {
            messages.Add(new ChatMessage(ChatRole.System, RagPrompt.BuildContext(citations)));
        }

        messages.AddRange(history);
        messages.Add(new ChatMessage(ChatRole.User, question));

        return new PreparedQuestion(conversation.Id, citations, messages);
    }

    private async Task<List<ChatMessage>> LoadHistoryAsync(
        Conversation? conversation,
        CancellationToken cancellationToken)
    {
        if (conversation is null)
        {
            return [];
        }

        List<ConversationMessage> previous = await context.ConversationMessages
            .Where(m => m.ConversationId == conversation.Id)
            .OrderByDescending(m => m.CreatedAt)
            .Take(HistoryMessageCount)
            .ToListAsync(cancellationToken);

        previous.Reverse();

        return [.. previous.Select(message => new ChatMessage(ToChatRole(message.Role), message.Content))];
    }

    private async Task SaveAnswerAsync(
        Guid conversationId,
        string answer,
        IReadOnlyList<Citation> citations,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(answer))
        {
            return;
        }

        context.ConversationMessages.Add(new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            Role = MessageRole.Assistant,
            Content = answer,
            Citations = citations.Count > 0 ? JsonSerializer.Serialize(citations) : null,
            CreatedAt = dateTimeProvider.UtcNow,
        });

        await context.SaveChangesAsync(cancellationToken);
    }

    private static ChatRole ToChatRole(MessageRole role) => role switch
    {
        MessageRole.User => ChatRole.User,
        MessageRole.Assistant => ChatRole.Assistant,
        _ => ChatRole.System,
    };

    private static string BuildTitle(string question) =>
        question.Length <= 60 ? question : string.Concat(question.AsSpan(0, 57), "...");

    private sealed record PreparedQuestion(
        Guid ConversationId,
        IReadOnlyList<Citation> Citations,
        List<ChatMessage> Messages);
}
