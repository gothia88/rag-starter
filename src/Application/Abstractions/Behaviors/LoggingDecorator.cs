using RagStarter.Application.Abstractions.Messaging;
using RagStarter.SharedKernel;
using Microsoft.Extensions.Logging;

namespace RagStarter.Application.Abstractions.Behaviors;

internal static class LoggingDecorator
{
    internal sealed class CommandHandler<TCommand, TResponse>(
        ICommandHandler<TCommand, TResponse> innerHandler,
        ILogger<CommandHandler<TCommand, TResponse>> logger)
        : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        public async Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken)
        {
            string name = typeof(TCommand).Name;

            logger.LogInformation("Processing command {Command}", name);
            Result<TResponse> result = await innerHandler.Handle(command, cancellationToken);

            Log(name, result.IsSuccess, result.Error, logger);

            return result;
        }
    }

    internal sealed class CommandBaseHandler<TCommand>(
        ICommandHandler<TCommand> innerHandler,
        ILogger<CommandBaseHandler<TCommand>> logger)
        : ICommandHandler<TCommand>
        where TCommand : ICommand
    {
        public async Task<Result> Handle(TCommand command, CancellationToken cancellationToken)
        {
            string name = typeof(TCommand).Name;

            logger.LogInformation("Processing command {Command}", name);
            Result result = await innerHandler.Handle(command, cancellationToken);

            Log(name, result.IsSuccess, result.Error, logger);

            return result;
        }
    }

    internal sealed class QueryHandler<TQuery, TResponse>(
        IQueryHandler<TQuery, TResponse> innerHandler,
        ILogger<QueryHandler<TQuery, TResponse>> logger)
        : IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        public async Task<Result<TResponse>> Handle(TQuery query, CancellationToken cancellationToken)
        {
            string name = typeof(TQuery).Name;

            logger.LogInformation("Processing query {Query}", name);
            Result<TResponse> result = await innerHandler.Handle(query, cancellationToken);

            Log(name, result.IsSuccess, result.Error, logger);

            return result;
        }
    }

    private static void Log(string name, bool isSuccess, Error error, ILogger logger)
    {
        if (isSuccess)
        {
            logger.LogInformation("Completed {Operation}", name);
        }
        else
        {
            logger.LogWarning("Completed {Operation} with error {@Error}", name, error);
        }
    }
}
