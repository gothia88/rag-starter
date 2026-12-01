using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace RagStarter.Web.Services;

/// <summary>
/// Typed client for the RagStarter API. Chat is consumed from the Server-Sent
/// Events endpoint with the BCL <see cref="SseParser"/> (new in .NET 10), which
/// handles framing, multi-line data and comments for us.
/// </summary>
public sealed class RagApiClient(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<DocumentDto>> GetDocumentsAsync(CancellationToken cancellationToken = default)
    {
        List<DocumentDto>? documents = await httpClient
            .GetFromJsonAsync<List<DocumentDto>>("api/documents", SerializerOptions, cancellationToken);

        return documents ?? [];
    }

    public async Task<Guid> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        using var fileContent = new StreamContent(content);

        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);

        HttpResponseMessage response = await httpClient.PostAsync("api/documents", form, cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        UploadResponse? payload = await response.Content
            .ReadFromJsonAsync<UploadResponse>(SerializerOptions, cancellationToken);

        return payload?.Id ?? Guid.Empty;
    }

    public async Task DeleteDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response = await httpClient
            .DeleteAsync($"api/documents/{documentId}", cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);
    }

    public IAsyncEnumerable<ChatEventDto> StreamChatAsync(
        ChatRequestDto request,
        CancellationToken cancellationToken = default) =>
        StreamChatCoreAsync(request, cancellationToken);

    private async IAsyncEnumerable<ChatEventDto> StreamChatCoreAsync(
        ChatRequestDto request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "api/chat/stream")
        {
            Content = JsonContent.Create(request, options: SerializerOptions),
        };

        using HttpResponseMessage response = await httpClient.SendAsync(
            httpRequest,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);

        await foreach (SseItem<string> item in SseParser.Create(stream).EnumerateAsync(cancellationToken))
        {
            if (string.IsNullOrWhiteSpace(item.Data))
            {
                continue;
            }

            ChatEventDto? streamEvent = JsonSerializer.Deserialize<ChatEventDto>(item.Data, SerializerOptions);

            if (streamEvent is not null)
            {
                yield return streamEvent;
            }
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(body) ? response.ReasonPhrase : body);
        }

        throw new HttpRequestException($"The API returned {(int)response.StatusCode}: {body}");
    }

    private sealed record UploadResponse(Guid Id);
}
