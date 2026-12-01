using RagStarter.Application.Abstractions.Data;
using RagStarter.Application.Abstractions.Messaging;
using RagStarter.Domain.Chat;
using RagStarter.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace RagStarter.Application.Chat.GetConversation;

internal sealed class GetConversationQueryHandler(IApplicationDbContext context)
    : IQueryHandler<GetConversationQuery, ConversationResponse>
{
    public async Task<Result<ConversationResponse>> Handle(
        GetConversationQuery query,
        CancellationToken cancellationToken)
    {
        Conversation? conversation = await context.Conversations
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == query.ConversationId, cancellationToken);

        if (conversation is null)
        {
            return Result.Failure<ConversationResponse>(ConversationErrors.NotFound(query.ConversationId));
        }

        List<ConversationMessageResponse> messages = await context.ConversationMessages
            .Where(m => m.ConversationId == query.ConversationId)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new ConversationMessageResponse(m.Role, m.Content, m.Citations, m.CreatedAt))
            .ToListAsync(cancellationToken);

        return new ConversationResponse(
            conversation.Id,
            conversation.Title,
            conversation.CreatedAt,
            messages);
    }
}
