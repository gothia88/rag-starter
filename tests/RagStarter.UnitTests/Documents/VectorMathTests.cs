using RagStarter.Infrastructure.Documents;
using Shouldly;
using Xunit;

namespace RagStarter.UnitTests.Documents;

public class VectorMathTests
{
    [Fact]
    public void CosineSimilarity_IdenticalVectors_ReturnsOne()
    {
        float[] vector = [0.1f, 0.2f, 0.3f, 0.4f];

        VectorMath.CosineSimilarity(vector, vector).ShouldBe(1.0, tolerance: 0.0001);
    }

    [Fact]
    public void CosineSimilarity_OrthogonalVectors_ReturnsZero()
    {
        float[] left = [1f, 0f];
        float[] right = [0f, 1f];

        VectorMath.CosineSimilarity(left, right).ShouldBe(0.0, tolerance: 0.0001);
    }

    [Fact]
    public void CosineSimilarity_SimilarVectors_ScoresHigherThanUnrelatedOnes()
    {
        float[] query = [1f, 1f, 0f];
        float[] similar = [1f, 0.9f, 0.1f];
        float[] unrelated = [0f, 0.1f, 1f];

        VectorMath.CosineSimilarity(query, similar)
            .ShouldBeGreaterThan(VectorMath.CosineSimilarity(query, unrelated));
    }

    [Fact]
    public void CosineSimilarity_EmptyVector_ReturnsZero()
    {
        VectorMath.CosineSimilarity([], [1f, 2f]).ShouldBe(0);
    }
}
