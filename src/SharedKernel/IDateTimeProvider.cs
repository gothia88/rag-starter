namespace RagStarter.SharedKernel;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}
