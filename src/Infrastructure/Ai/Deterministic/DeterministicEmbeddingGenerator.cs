using System.Numerics.Tensors;
using Microsoft.Extensions.AI;

namespace RagStarter.Infrastructure.Ai.Deterministic;

/// <summary>
/// Deterministic bag-of-words embedding generator. Identical text always maps to
/// an identical vector and texts sharing words are similar, which is enough to
/// exercise retrieval offline in tests.
/// </summary>
internal sealed class DeterministicEmbeddingGenerator(int dimensions)
    : IEmbeddingGenerator<string, Embedding<float>>
{
    private static readonly char[] Separators = [' ', '\n', '\r', '\t', '.', ',', ';', ':', '!', '?', '(', ')', '[', ']'];

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);

        int size = Math.Max(8, dimensions);
        var embeddings = new List<Embedding<float>>();

        foreach (string value in values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            embeddings.Add(new Embedding<float>(CreateVector(value, size)));
        }

        return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(embeddings));
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType == typeof(IEmbeddingGenerator) ? this : null;

    public void Dispose()
    {
    }

    private static float[] CreateVector(string text, int size)
    {
        var vector = new float[size];

        foreach (string word in text.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            int index = (int)((uint)StringComparer.OrdinalIgnoreCase.GetHashCode(word) % (uint)size);
            vector[index] += 1f;
        }

        float norm = TensorPrimitives.Norm(vector);

        if (norm > 0)
        {
            TensorPrimitives.Divide(vector, norm, vector);
        }

        return vector;
    }
}
