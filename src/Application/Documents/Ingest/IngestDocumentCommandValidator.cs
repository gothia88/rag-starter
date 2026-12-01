using FluentValidation;

namespace RagStarter.Application.Documents.Ingest;

public sealed class IngestDocumentCommandValidator : AbstractValidator<IngestDocumentCommand>
{
    public const long MaxSizeInBytes = 20 * 1024 * 1024;

    public IngestDocumentCommandValidator()
    {
        RuleFor(c => c.FileName).NotEmpty().MaximumLength(260);
        RuleFor(c => c.ContentType).NotEmpty().MaximumLength(200);
        RuleFor(c => c.SizeInBytes)
            .GreaterThan(0)
            .LessThanOrEqualTo(MaxSizeInBytes)
            .WithMessage($"The maximum supported file size is {MaxSizeInBytes / 1024 / 1024} MB.");
        RuleFor(c => c.Content).NotNull();
    }
}
