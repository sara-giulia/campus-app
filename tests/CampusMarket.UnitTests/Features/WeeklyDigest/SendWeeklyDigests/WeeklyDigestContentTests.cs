using CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

namespace CampusMarket.UnitTests.Features.WeeklyDigest.SendWeeklyDigests;

public class WeeklyDigestContentTests
{
    private static readonly Guid ListingId = new("11111111-1111-1111-1111-111111111111");

    private static WeeklyDigestContent Build(int priceChanges, int newListings, int lostOffers) => new(
        "Ana Pop",
        Enumerable.Repeat(new DigestPriceChange(ListingId, "Casio calculator", 25m, 20m), priceChanges).ToList(),
        Enumerable.Repeat(new DigestListing(ListingId, "Casio calculator", 25m), newListings).ToList(),
        Enumerable.Repeat(new DigestLostOffer(ListingId, "Casio calculator", 15m), lostOffers).ToList());

    [Fact]
    public void Given_ThreeEmptyLists_When_Checking_Then_IsEmpty()
    {
        var content = Build(0, 0, 0);

        content.IsEmpty.Should().BeTrue();
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(0, 0, 1)]
    public void Given_OneListWithAnItem_When_Checking_Then_IsNotEmpty(int priceChanges, int newListings, int lostOffers)
    {
        var content = Build(priceChanges, newListings, lostOffers);

        content.IsEmpty.Should().BeFalse();
    }
}
