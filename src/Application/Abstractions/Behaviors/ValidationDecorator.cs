using FluentValidation;
using FluentValidation.Results;
using RagStarter.Application.Abstractions.Messaging;
using RagStarter.SharedKernel;

namespace RagStarter.Application.Abstractions.Behaviors;

internal static class ValidationDecorator
{
    internal sealed class CommandHandler<TCommand, TResponse>(
        ICommandHandler<TCommand, TResponse> innerHandler,
        IEnumerable<IValidator<TCommand>> validators)
        : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        public async Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken)
        {
            ValidationFailure[] failures = await ValidateAsync(command, validators);

            return failures.Length == 0
                ? await innerHandler.Handle(command, cancellationToken)
                : Result.Failure<TResponse>(CreateValidationError(failures));
        }
    }

    internal sealed class CommandBaseHandler<TCommand>(
        ICommandHandler<TCommand> innerHandler,
        IEnumerable<IValidator<TCommand>> validators)
        : ICommandHandler<TCommand>
        where TCommand : ICommand
    {
        public async Task<Result> Handle(TCommand command, CancellationToken cancellationToken)
        {
            ValidationFailure[] failures = await ValidateAsync(command, validators);

            return failures.Length == 0
                ? await innerHandler.Handle(command, cancellationToken)
                : Result.Failure(CreateValidationError(failures));
        }
    }

    internal sealed class QueryHandler<TQuery, TResponse>(
        IQueryHandler<TQuery, TResponse> innerHandler,
        IEnumerable<IValidator<TQuery>> validators)
        : IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        public async Task<Result<TResponse>> Handle(TQuery query, CancellationToken cancellationToken)
        {
            ValidationFailure[] failures = await ValidateAsync(query, validators);

            return failures.Length == 0
                ? await innerHandler.Handle(query, cancellationToken)
                : Result.Failure<TResponse>(CreateValidationError(failures));
        }
    }

    private static async Task<ValidationFailure[]> ValidateAsync<T>(
        T instance,
        IEnumerable<IValidator<T>> validators)
    {
        if (!validators.Any())
        {
            return [];
        }

        var context = new ValidationContext<T>(instance);

        ValidationResult[] results = await Task.WhenAll(
            validators.Select(validator => validator.ValidateAsync(context)));

        return [.. results
            .Where(result => !result.IsValid)
            .SelectMany(result => result.Errors)];
    }

    private static ValidationError CreateValidationError(ValidationFailure[] failures) =>
        new([.. failures.Select(f => Error.Validation(f.ErrorCode, f.ErrorMessage))]);
}
