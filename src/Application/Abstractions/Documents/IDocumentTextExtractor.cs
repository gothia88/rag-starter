namespace RagStarter.Application.Abstractions.Documents;

/// <summary>
/// Turns an uploaded file into plain text. Implemented in Infrastructure (plain text,
/// markdown, CSV, JSON and PDF) so the Application layer never depends on a parser.
/// </summary>
public interface IDocumentTextExtractor
{
    bool CanHandle(string fileName);

    Task<string> ExtractAsync(Stream content, string fileName, CancellationToken cancellationToken = default);
}
