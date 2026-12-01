using System.Numerics.Tensors;

namespace RagStarter.Infrastructure.Documents;

internal static class VectorMath
{
    /// <summary>
    /// Cosine similarity in [-1, 1]. Both vectors are compared at the shorter
    /// length so a dimension mismatch degrades instead of throwing.
    /// </summary>
    public static double CosineSimilarity(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        int length = Math.Min(left.Length, right.Length);

        if (length == 0)
        {
            return 0;
        }

        ReadOnlySpan<float> a = left[..length];
        ReadOnlySpan<float> b = right[..length];

        float dot = TensorPrimitives.Dot(a, b);
        float magnitude = TensorPrimitives.Norm(a) * TensorPrimitives.Norm(b);

        return magnitude == 0 ? 0 : dot / magnitude;
    }
}
