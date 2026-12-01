using System.Text;
using RagStarter.Application.Abstractions.Documents;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace RagStarter.Infrastructure.Documents;

/// <summary>
/// Extracts plain text from text-like files and PDFs. Adding Office formats is a
/// matter of one more branch (e.g. DocumentFormat.OpenXml for .docx).
/// </summary>
internal sealed partial class FileTextExtractor : IDocumentTextExtractor
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".markdown", ".csv", ".json", ".log", ".pdf",
    };

    public bool CanHandle(string fileName) =>
        SupportedExtensions.Contains(Path.GetExtension(fileName));

    public async Task<string> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        string extension = Path.GetExtension(fileName).ToLowerInvariant();

        if (extension == ".pdf")
        {
            return ExtractPdf(content, cancellationToken);
        }

        using var reader = new StreamReader(
            content,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            bufferSize: 16 * 1024,
            leaveOpen: true);

        return await reader.ReadToEndAsync(cancellationToken);
    }

    private static string ExtractPdf(Stream content, CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();

        using PdfDocument pdf = PdfDocument.Open(content);

        foreach (Page page in pdf.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();

            builder.AppendLine(page.Text);
            builder.AppendLine();
        }

        // PdfPig reports one line per PDF text line. Collapse those hard breaks so
        // the chunker sees paragraphs (double newlines) rather than word fragments.
        return SoftLineBreak().Replace(
            builder.ToString().Replace("\r\n", "\n").Trim(),
            " ");
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"(?<!\n)\n(?!\n)")]
    private static partial System.Text.RegularExpressions.Regex SoftLineBreak();
}
