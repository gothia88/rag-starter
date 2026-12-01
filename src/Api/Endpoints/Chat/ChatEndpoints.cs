using System.Text.Json;
using System.Text.Json.Serialization;
using RagStarter.Api.Infrastructure;
using RagStarter.Application.Abstractions.Messaging;
using RagStarter.Application.Chat.Ask;
using RagStarter.Application.Chat.GetConversation;
using RagStarter.SharedKernel;

namespace RagStarter.Api.Endpoints.Chat;

public sealed record ChatRequest(Guid? ConversationId, string Question, int? TopK);

public static class ChatEndpoints
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static IEndpointRouteBuilder MapChatEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/chat").WithTags("Chat");

        // Server-Sent Events: one `data: {...}` frame per ChatStreamEvent.
        group.MapPost("/stream", StreamChatAsync)
            .WithName("StreamChat")
            .WithSummary("Ask a question grounded in the ingested documents (SSE).");

        group.MapGet("/conversations/{conversationId:guid}", async (
            Guid conversationId,
            IQueryHandler<GetConversationQuery, ConversationResponse> handler,
            CancellationToken cancellationToken) =>
        {
            Result<ConversationResponse> result = await handler
                .Handle(new GetConversationQuery(conversationId), cancellationToken);

            return result.Match(Results.Ok, CustomResults.Problem);
        })
        .WithName("GetConversation");

        return app;
    }

    private static async Task StreamChatAsync(
        ChatRequest request,
        HttpContext httpContext,
        IAskQuestionHandler handler,
        CancellationToken cancellationToken)
    {
        HttpResponse response = httpContext.Response;

        response.Headers.ContentType = "text/event-stream; charset=utf-8";
        response.Headers.CacheControl = "no-cache";
        response.Headers["X-Accel-Buffering"] = "no";

        try
        {
            await foreach (ChatStreamEvent streamEvent in handler.StreamAsync(
                new AskQuestionRequest(request.ConversationId, request.Question, request.TopK ?? 5),
                cancellationToken))
            {
                await WriteEventAsync(response, streamEvent, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Client went away; nothing to report.
        }
        catch (Exception exception)
        {
            await WriteEventAsync(
                response,
                new ChatStreamEvent(ChatStreamEventKind.Error, exception.Message),
                CancellationToken.None);
        }
    }

    private static async Task WriteEventAsync(
        HttpResponse response,
        ChatStreamEvent streamEvent,
        CancellationToken cancellationToken)
    {
        string payload = JsonSerializer.Serialize(streamEvent, SerializerOptions);

        await response.WriteAsync($"data: {payload}\n\n", cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }
}
