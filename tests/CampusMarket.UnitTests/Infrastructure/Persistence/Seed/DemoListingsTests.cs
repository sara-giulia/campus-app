using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Infrastructure.Persistence.Seed;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Infrastructure.Persistence.Seed;

public class DemoListingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Given_NoSellerIds_When_BuildingListings_Then_ThrowsArgumentException()
    {
        var sellerIds = new List<Guid>();

        Action act = () => DemoListings.BuildListings(sellerIds, Now);

        act.Should().Throw<ArgumentException>().WithParameterName("sellerIds");
    }

    [Fact]
    public void Given_OnlyAnEmptySellerId_When_BuildingListings_Then_SkipsEveryListing()
    {
        var sellerIds = new List<Guid> { Guid.Empty };

        var listings = DemoListings.BuildListings(sellerIds, Now);

        listings.Should().BeEmpty();
    }

    [Fact]
    public void Given_SameSellerIdTwice_When_BuildingListings_Then_ReservationFailsAndEveryListingStaysActive()
    {
        var sellerId = Guid.NewGuid();
        var sellerIds = new List<Guid> { sellerId, sellerId };

        var listings = DemoListings.BuildListings(sellerIds, Now);

        listings.Should().HaveCount(DemoListings.ListingCount);
        listings.Should().OnlyContain(l => l.Status == ListingStatus.Active);
    }

    [Fact]
    public void Given_SeveralSellerIds_When_BuildingListings_Then_SoldAndReservedTemplatesReachTheirFinalStatus()
    {
        var sellerIds = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();

        var listings = DemoListings.BuildListings(sellerIds, Now);

        listings.Should().HaveCount(DemoListings.ListingCount);
        listings.Should().Contain(l => l.Status == ListingStatus.Sold);
        listings.Should().Contain(l => l.Status == ListingStatus.Reserved);
        listings.Should().Contain(l => l.Status == ListingStatus.Active);
    }

    [Fact]
    public void Given_DemoCatalog_When_ReadingCounts_Then_ActiveListingCountAndMemberCountMatchTheData()
    {
        var sellerIds = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();
        var listings = DemoListings.BuildListings(sellerIds, Now);

        var activeCount = DemoListings.ActiveListingCount;
        var memberCount = DemoListings.MemberCount;

        activeCount.Should().BePositive();
        activeCount.Should().Be(listings.Count(l => l.Status == ListingStatus.Active));
        memberCount.Should().BePositive();
    }

    [Fact]
    public void Given_Hasher_When_BuildingMembers_Then_ReturnsMembersWithHashedPassword()
    {
        var hasher = new FakePasswordHasher();

        var members = DemoListings.BuildMembers(hasher, "demo-password", Now);

        members.Should().HaveCount(DemoListings.MemberCount);
        members.Should().OnlyContain(m => m.PasswordHash != null && m.PasswordHash != "demo-password");
    }

    [Fact]
    public void Given_HasherThatReturnsEmpty_When_BuildingMembers_Then_SkipsInvalidMembers()
    {
        var hasher = new EmptyHashPasswordHasher();

        var members = DemoListings.BuildMembers(hasher, "any", Now);

        members.Should().BeEmpty();
    }

    private sealed class EmptyHashPasswordHasher : CampusMarket.Api.Domain.Members.IPasswordHasher
    {
        public string Hash(string password) => string.Empty;
        public bool Verify(string password, string hash) => false;
    }
}
