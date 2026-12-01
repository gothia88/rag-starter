using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace RagStarter.IntegrationTests;

public class RagFlowTests : IClassFixture<RagApiFactory>
{
    private readonly HttpClient _client;

    public RagFlowTests(RagApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_ReturnsHealthy()
    {
        HttpResponseMessage response = await _client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Upload_Then_Ask_ReturnsGroundedStreamingAnswer()
    {
        using var form = new MultipartFormDataContent();
        var file = new StringContent(
            "Refund policy: refunds are processed within five business days. " +
            "Contact support if your refund takes longer than that.",
            Encoding.UTF8);

        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", "refund-policy.txt");

        HttpResponseMessage upload = await _client.PostAsync("/api/documents", form);

        upload.StatusCode.ShouldBe(HttpStatusCode.Created);

        List<DocumentDto>? documents = await _client.GetFromJsonAsync<List<DocumentDto>>("/api/documents");

        documents.ShouldNotBeNull();
        documents.ShouldContain(document => document.FileName == "refund-policy.txt" && document.ChunkCount > 0);

        HttpResponseMessage chat = await _client.PostAsJsonAsync("/api/chat/stream", new
        {
            conversationId = (Guid?)null,
            question = "How long do refunds take?",
            topK = 3,
        });

        chat.StatusCode.ShouldBe(HttpStatusCode.OK);
        chat.Content.Headers.ContentType!.MediaType.ShouldBe("text/event-stream");

        string body = await chat.Content.ReadAsStringAsync();

        body.ShouldContain("\"kind\":\"Citations\"");
        body.ShouldContain("refund-policy.txt");

        List<ChatStreamEventDto> events = [.. body
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith("data: ", StringComparison.Ordinal))
            .Select(line => JsonSerializer.Deserialize<ChatStreamEventDto>(
                line["data: ".Length..],
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!)];

        events.ShouldNotBeEmpty();
        events[0].Kind.ShouldBe("Citations");
        events[0].Citations.ShouldNotBeNull();
        events[0].Citations.ShouldNotBeEmpty();
        events[^1].Kind.ShouldBe("Completed");
        events[^1].ConversationId.ShouldNotBeNull();

        // Delta frames are token/word sized, so reassemble the answer before asserting.
        string answer = string.Concat(events
            .Where(streamEvent => streamEvent.Kind == "Delta")
            .Select(streamEvent => streamEvent.Text));

        answer.ShouldContain("deterministic provider");
    }

    [Fact]
    public async Task Upload_UnsupportedFile_ReturnsProblemDetails()
    {
        using var form = new MultipartFormDataContent();
        var file = new StringContent("binary", Encoding.UTF8);

        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "picture.png");

        HttpResponseMessage response = await _client.PostAsync("/api/documents", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        string body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("UnsupportedFileType");
    }

    private sealed record DocumentDto(
        Guid Id,
        string FileName,
        string ContentType,
        long SizeInBytes,
        string Status,
        int ChunkCount,
        DateTime UploadedAt);

    private sealed record CitationDto(Guid DocumentId, string FileName, int ChunkIndex, string Text, double Score);

    private sealed record ChatStreamEventDto(
        string Kind,
        string? Text,
        List<CitationDto>? Citations,
        Guid? ConversationId);
}
