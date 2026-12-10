using CampusMarket.Api.Infrastructure.Search;

namespace CampusMarket.UnitTests.Infrastructure.Search;

public class ListingPhotoEmbeddingTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid PhotoId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ListingId = new("22222222-2222-2222-2222-222222222222");
    private static readonly float[] FirstVector = [0.6f, 0.8f, 0f];
    private static readonly float[] SecondVector = [0f, 0.6f, 0.8f];

    [Fact]
    public void Given_Values_When_Creating_Then_SetsEveryField()
    {
        var embedding = ListingPhotoEmbedding.Create(PhotoId, ListingId, FirstVector, "clip", Now);

        embedding.PhotoId.Should().Be(PhotoId);
        embedding.ListingId.Should().Be(ListingId);
        embedding.Embedding.ToArray().Should().Equal(0.6f, 0.8f, 0f);
        embedding.Model.Should().Be("clip");
        embedding.IndexedAt.Should().Be(Now);
    }

    [Fact]
    public void Given_Embedding_When_Replacing_Then_UpdatesVectorModelAndTimeKeepsIds()
    {
        var embedding = ListingPhotoEmbedding.Create(PhotoId, ListingId, FirstVector, "clip", Now);

        embedding.Replace(SecondVector, "clip-v2", Now.AddHours(1));

        embedding.PhotoId.Should().Be(PhotoId);
        embedding.ListingId.Should().Be(ListingId);
        embedding.Embedding.ToArray().Should().Equal(0f, 0.6f, 0.8f);
        embedding.Model.Should().Be("clip-v2");
        embedding.IndexedAt.Should().Be(Now.AddHours(1));
    }
}
