using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.GetPublicProfile;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Members.GetPublicProfile;

// The handler asks only for the seller's Active listings, newest first.
public class GetPublicProfileHandlerTargetedLoadTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static Listing NewListing(Guid sellerId, string title, DateTimeOffset createdAt)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, title, Category.Textbook, Condition.Good, 25m, createdAt)).Value;
        listing.Publish(Now.AddDays(30));
        return listing;
    }

    [Fact]
    public async Task Given_ListingsOfSeveralSellersAndStatuses_When_Handling_Then_ReturnsOnlyTheSellersActiveNewestFirst()
    {
        var seller = Member.Create("Ana Pop", "ana@campus.ro", Now).Value;
        var other = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[other.Id] = other;
        var old = NewListing(seller.Id, "Old", Now);
        var recent = NewListing(seller.Id, "Recent", Now.AddHours(3));
        var hidden = NewListing(seller.Id, "Hidden", Now.AddHours(4));
        hidden.Hide();
        var reserved = NewListing(seller.Id, "Reserved", Now.AddHours(5));
        reserved.Reserve(other.Id, Now);
        var draft = Listing.Create(new Listing.NewListing(seller.Id, "Draft", Category.Textbook, Condition.Good, 5m, Now)).Value;
        var foreign = NewListing(other.Id, "Foreign", Now.AddHours(6));
        var listings = new FakeListingRepository();
        foreach (var l in new[] { old, recent, hidden, reserved, draft, foreign })
            listings.Items[l.Id] = l;
        var handler = new GetPublicProfileHandler(
            members, listings, new FakeReviewRepository(), new FakePhotoRepository(), new FixedTimeProvider(Now));

        var result = await handler.HandleAsync(new GetPublicProfileQuery(seller.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveListings.Select(l => l.Id).Should().Equal(recent.Id, old.Id);
        listings.GetAllCount.Should().Be(0);
    }
}
