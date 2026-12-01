using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenAI;
using RagStarter.Infrastructure.Ai.Deterministic;
using System.ClientModel;

namespace RagStarter.Infrastructure.Ai;

public static class AiServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IChatClient"/> and <see cref="IEmbeddingGenerator{TInput,TEmbedding}"/>.
    ///
    /// Everything goes through <see cref="IChatClient"/> middleware, so logging and
    /// OpenTelemetry traces (prompts, completions, token usage) come for free and
    /// no provider type ever leaks into the Application layer.
    ///
    /// Configuration is read when the services are resolved (not at registration
    /// time), so tests and host overrides can replace the provider without touching
    /// application code.
    /// </summary>
    public static IServiceCollection AddAi(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton(_ => AiOptions.FromConfiguration(configuration));

        services.AddChatClient(serviceProvider =>
        {
            AiOptions options = serviceProvider.GetRequiredService<AiOptions>();

            if (IsDeterministic(options.Provider))
            {
                return new DeterministicChatClient();
            }

            ILoggerFactory loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();

            return new ChatClientBuilder(CreateOpenAiClient(options)
                    .GetChatClient(options.ChatModel)
                    .AsIChatClient())
                .UseLogging(loggerFactory)
                .UseOpenTelemetry()
                .Build();
        });

        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(serviceProvider =>
        {
            AiOptions options = serviceProvider.GetRequiredService<AiOptions>();

            return IsDeterministic(options.Provider)
                ? new DeterministicEmbeddingGenerator(options.EmbeddingDimensions)
                : CreateOpenAiClient(options)
                    .GetEmbeddingClient(options.EmbeddingModel)
                    .AsIEmbeddingGenerator(options.EmbeddingDimensions);
        });

        return services;
    }

    private static bool IsDeterministic(string provider) =>
        provider.Equals("Deterministic", StringComparison.OrdinalIgnoreCase);

    private static OpenAIClient CreateOpenAiClient(AiOptions options)
    {
        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = new Uri(options.Endpoint),
        };

        string apiKey = string.IsNullOrWhiteSpace(options.ApiKey) ? "not-required" : options.ApiKey;

        return new OpenAIClient(new ApiKeyCredential(apiKey), clientOptions);
    }
}
