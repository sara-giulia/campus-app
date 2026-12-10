extern alias api;

using api::CampusMarket.Api.Common.Categories;
using api::CampusMarket.Api.Infrastructure.ML;
using api::CampusMarket.Api.Infrastructure.Observability;
using CampusMarket.ML.Tests.Support;
using Microsoft.Extensions.Options;

namespace CampusMarket.ML.Tests;

// Loads the text part of CLIP ViT-B/32 through the API's own ClipTextEmbedder (mirror of ClipPhotoCategorySuggester
// on the image side) and checks that: titles become 512-d unit vectors, the model name is pinned, and the
// tokenizer the embedder uses lines up with the reference ids. Skipped when the --with-text files are missing.
public sealed class ClipTextEmbedderTests : IDisposable
{
    private readonly CampusMarketMeters _meters = new();

    public void Dispose() => _meters.Dispose();

    private ClipTextEmbedder CreateEmbedder() => new(
        Options.Create(new PhotoCategoryOptions { ModelPath = PhotoModelFactAttribute.ModelFolder }),
        new MetricsRegistry(_meters, TimeProvider.System));

    [PhotoTextModelFact]
    public void Given_RealTextModel_When_Embedding_Then_ReturnsUnitVectorOf512()
    {
        using var embedder = CreateEmbedder();

        var vector = embedder.Embed("a photo of a laptop");

        vector.Should().HaveCount(512);
        Math.Sqrt(vector.Sum(v => (double)v * v)).Should().BeApproximately(1, 1e-4);
    }

    [PhotoTextModelFact]
    public void Given_RealTextModel_When_ReadingModelName_Then_MatchesPinnedRevision()
    {
        using var embedder = CreateEmbedder();

        ((api::CampusMarket.Api.Common.Search.IClipTextEmbedder)embedder).ModelName
            .Should().Be(ClipTextEmbedder.ModelName);
    }

    [PhotoTextModelFact]
    public void Given_RealTokenizer_When_Tokenising_Then_ProducesTheReferenceIds()
    {
        var tokenizer = ClipTokenizer.Load(PhotoModelFactAttribute.ModelFolder);

        // Reference ids from the same tokenizer.json of the pinned model revision (Hugging Face tokenizers).
        tokenizer.TokenIds("a photo of a laptop.").Should().Equal(49406, 320, 1125, 539, 320, 10464, 269, 49407);
        tokenizer.TokenIds("a photo of an Arduino board.").Should().Equal(49406, 320, 1125, 539, 550, 25398, 1972, 269, 49407);
    }

    [PhotoTextModelFact]
    public void Given_TitleLongerThanContextWindow_When_Embedding_Then_TruncatesAndReturnsUnitVector()
    {
        using var embedder = CreateEmbedder();
        // A title whose token count is well above MaxTokens (77); the embedder must truncate and still return a unit vector.
        var longTitle = string.Join(' ', Enumerable.Repeat("laptop", 90));

        var vector = embedder.Embed(longTitle);

        vector.Should().HaveCount(512);
        Math.Sqrt(vector.Sum(v => (double)v * v)).Should().BeApproximately(1, 1e-4);
    }

    [PhotoTextModelFact]
    public void Given_RealEmbedder_When_Disposed_Then_DoesNotThrow()
    {
        var embedder = CreateEmbedder();

        var act = embedder.Dispose;

        act.Should().NotThrow();
    }
}
