using CampusMarket.Api.Infrastructure.Search;

namespace CampusMarket.UnitTests.Infrastructure.Search;

public class ListingTitleEmbeddingTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ListingId = new("22222222-2222-2222-2222-222222222222");
    private static readonly float[] FirstVector = [0.6f, 0.8f, 0f];
    private static readonly float[] SecondVector = [0f, 0.6f, 0.8f];

    [Fact]
    public void Given_Values_When_Creating_Then_SetsEveryField()
    {
        var embedding = ListingTitleEmbedding.Create(ListingId, FirstVector, "clip-text", "hash-1", Now);

        embedding.ListingId.Should().Be(ListingId);
        embedding.Embedding.ToArray().Should().Equal(0.6f, 0.8f, 0f);
        embedding.Model.Should().Be("clip-text");
        embedding.TextHash.Should().Be("hash-1");
        embedding.IndexedAt.Should().Be(Now);
    }

    [Fact]
    public void Given_Embedding_When_Replacing_Then_UpdatesVectorModelHashAndTimeKeepsId()
    {
        var embedding = ListingTitleEmbedding.Create(ListingId, FirstVector, "clip-text", "hash-1", Now);

        embedding.Replace(SecondVector, "clip-text-v2", "hash-2", Now.AddHours(1));

        embedding.ListingId.Should().Be(ListingId);
        embedding.Embedding.ToArray().Should().Equal(0f, 0.6f, 0.8f);
        embedding.Model.Should().Be("clip-text-v2");
        embedding.TextHash.Should().Be("hash-2");
        embedding.IndexedAt.Should().Be(Now.AddHours(1));
    }

    [Fact]
    public void Given_SameTitle_When_Hashing_Then_ProducesSameHash()
    {
        var a = ListingTitleEmbedding.HashOf("Casti wireless");
        var b = ListingTitleEmbedding.HashOf(" Casti wireless ");
        var c = ListingTitleEmbedding.HashOf("CASTI Wireless");

        a.Should().Be(b);
        b.Should().Be(c);
    }

    [Fact]
    public void Given_DifferentTitles_When_Hashing_Then_ProducesDifferentHashes()
    {
        var a = ListingTitleEmbedding.HashOf("Casti wireless");
        var b = ListingTitleEmbedding.HashOf("Casti cu fir");

        a.Should().NotBe(b);
    }
}
