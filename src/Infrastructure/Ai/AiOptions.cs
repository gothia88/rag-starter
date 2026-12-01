using Microsoft.Extensions.Configuration;

namespace RagStarter.Infrastructure.Ai;

/// <summary>
/// Model configuration. Read manually from <see cref="Microsoft.Extensions.Configuration.IConfiguration"/>
/// so the Infrastructure project needs no options/binder package.
/// </summary>
public sealed class AiOptions
{
    /// <summary>OpenAICompatible | Deterministic.</summary>
    public string Provider { get; init; } = "OpenAICompatible";

    /// <summary>
    /// Any OpenAI-compatible base URL:
    /// Ollama -> http://localhost:11434/v1,
    /// Foundry Local -> http://localhost:5273/v1,
    /// LM Studio / vLLM / OpenRouter -> their base URL.
    /// </summary>
    public string Endpoint { get; init; } = "http://localhost:11434/v1";

    public string ApiKey { get; init; } = "local";

    public string ChatModel { get; init; } = "llama3.2";

    public string EmbeddingModel { get; init; } = "nomic-embed-text";

    public int EmbeddingDimensions { get; init; } = 768;

    public float Temperature { get; init; } = 0.2f;

    public int MaxOutputTokens { get; init; } = 1024;

    public static AiOptions FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new AiOptions
        {
            Provider = configuration["AI:Provider"] ?? "OpenAICompatible",
            Endpoint = configuration["AI:Endpoint"] ?? "http://localhost:11434/v1",
            ApiKey = configuration["AI:ApiKey"] ?? "local",
            ChatModel = configuration["AI:ChatModel"] ?? "llama3.2",
            EmbeddingModel = configuration["AI:EmbeddingModel"] ?? "nomic-embed-text",
            EmbeddingDimensions = int.TryParse(configuration["AI:EmbeddingDimensions"], out int dimensions)
                ? dimensions
                : 768,
            Temperature = float.TryParse(configuration["AI:Temperature"], out float temperature)
                ? temperature
                : 0.2f,
            MaxOutputTokens = int.TryParse(configuration["AI:MaxOutputTokens"], out int maxTokens)
                ? maxTokens
                : 1024,
        };
    }
}
