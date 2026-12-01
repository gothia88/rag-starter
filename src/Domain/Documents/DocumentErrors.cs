using RagStarter.SharedKernel;

namespace RagStarter.Domain.Documents;

public static class DocumentErrors
{
    public static Error NotFound(Guid documentId) =>
        Error.NotFound("Documents.NotFound", $"Document with Id = '{documentId}' was not found.");

    public static Error UnsupportedFileType(string fileName) =>
        Error.Validation(
            "Documents.UnsupportedFileType",
            $"'{fileName}' is not supported. Allowed types: .txt, .md, .csv, .json, .pdf.");

    public static Error EmptyContent(string fileName) =>
        Error.Validation("Documents.EmptyContent", $"'{fileName}' did not contain any readable text.");

    public static Error FileTooLarge(long sizeInBytes, long maxSizeInBytes) =>
        Error.Validation(
            "Documents.FileTooLarge",
            $"The file is {sizeInBytes / 1024 / 1024} MB; the limit is {maxSizeInBytes / 1024 / 1024} MB.");

    public static Error AlreadyExists(string fileName) =>
        Error.Conflict("Documents.AlreadyExists", $"A document named '{fileName}' has already been ingested.");
}
