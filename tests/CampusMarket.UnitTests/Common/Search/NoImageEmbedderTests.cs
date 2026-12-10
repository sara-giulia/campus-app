using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Common.Search;

public class NoImageEmbedderTests
{
    [Fact]
    public void Given_NoImageEmbedder_When_ReadingModelName_Then_ReturnsNone()
    {
        var embedder = new NoImageEmbedder();

        embedder.ModelName.Should().Be("none");
    }

    [Fact]
    public void Given_NoImageEmbedder_When_Embedding_Then_ReturnsUnavailableFailure()
    {
        var embedder = new NoImageEmbedder();

        var result = embedder.Embed([1, 2, 3]);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(NoImageEmbedder.Unavailable);
    }

    [Fact]
    public void Given_UnavailableError_Then_IsAValidationError()
    {
        NoImageEmbedder.Unavailable.Type.Should().Be(ErrorType.Validation);
        NoImageEmbedder.Unavailable.Code.Should().Be("PhotoEmbedding.Unavailable");
        NoImageEmbedder.Unavailable.Message.Should().Be("Search by photo is not available right now.");
    }
}
