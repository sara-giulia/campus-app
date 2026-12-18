using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Favorites;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Favorites.GetMyFavorites;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Favorites.GetMyFavorites;

// The handler loads only the listings of the member's favorites; every rule and the paging stay as they were.
public class GetMyFavoritesHandlerTargetedLoadTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly Member _me = Member.Create("Ana Pop", "ana@campus.ro", Now).Value;
    private readonly Member _okSeller = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
    private readonly Member _blockedSeller = Member.Create("Dan Popa", "dan@campus.ro", Now).Value;
    private readonly Member _suspendedSeller = Member.Create("Maria Rus", "maria@campus.ro", Now).Value;
    private readonly Member _stranger = Member.Create("Radu Vlad", "radu@campus.ro", Now).Value;
    private readonly FakeListingRepository _listings = new();
    private readonly FakeFavoriteRepository _favorites = new();
    private readonly FakeMemberBlockRepository _blocks = new();
    private readonly FakeMemberRepository _members = new();
    private readonly GetMyFavoritesHandler _handler;

    public GetMyFavoritesHandlerTargetedLoadTests()
    {
        _suspendedSeller.Suspend(Guid.NewGuid(), "spam", null, Now);
        foreach (var m in new[] { _me, _okSeller, _blockedSeller, _suspendedSeller, _stranger })
            _members.Items[m.Id] = m;
        _blocks.Add(MemberBlock.Create(_me.Id, _blockedSeller.Id, Now).Value);
        _handler = new GetMyFavoritesHandler(_favorites, _listings, _blocks, _members, new FixedTimeProvider(Now.AddHours(1)));
    }

    private Listing Add(Member seller, string title, DateTimeOffset createdAt)
    {
        var listing = Listing.Create(new Listing.NewListing(seller.Id, title, Category.Textbook, Condition.Good, 25m, createdAt)).Value;
        listing.Publish(Now.AddDays(30));
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private void Save(Member member, Listing listing, DateTimeOffset at) =>
        _favorites.Items.Add(Favorite.Create(member.Id, listing, at).Value);

    [Fact]
    public async Task Given_MixedListingsAndFavorites_When_Handling_Then_AppliesEveryRuleOnTheLoadedListingsOnly()
    {
        var shown1 = Add(_okSeller, "Algebra", Now);
        var shown2 = Add(_okSeller, "Physics", Now);
        var shown3 = Add(_okSeller, "Chemistry", Now);
        var hidden = Add(_okSeller, "Hidden", Now);
        var expired = Add(_okSeller, "Expired", Now);
        var fromBlocked = Add(_blockedSeller, "Blocked seller", Now);
        var fromSuspended = Add(_suspendedSeller, "Suspended seller", Now);
        var notFavorited = Add(_okSeller, "Never saved", Now);
        var strangers = Add(_okSeller, "Saved by a stranger", Now);
        Save(_me, shown1, Now.AddMinutes(1));
        Save(_me, shown2, Now.AddMinutes(2));
        Save(_me, shown3, Now.AddMinutes(3));
        Save(_me, hidden, Now.AddMinutes(4));
        Save(_me, expired, Now.AddMinutes(5));
        Save(_me, fromBlocked, Now.AddMinutes(6));
        Save(_me, fromSuspended, Now.AddMinutes(7));
        Save(_stranger, strangers, Now.AddMinutes(8));
        // A listing is hidden or expires after it was saved.
        hidden.Hide();
        expired.Expire(Now.AddDays(31));
        Save(_stranger, notFavorited, Now.AddMinutes(9));

        var secondPage = await _handler.HandleAsync(new GetMyFavoritesQuery(_me.Id, 2, 2), CancellationToken.None);
        var firstPage = await _handler.HandleAsync(new GetMyFavoritesQuery(_me.Id, 1, 2), CancellationToken.None);

        firstPage.Value.Items.Select(i => i.ListingId).Should().Equal(shown3.Id, shown2.Id);
        firstPage.Value.TotalCount.Should().Be(3);
        secondPage.Value.Items.Select(i => i.ListingId).Should().Equal(shown1.Id);
        secondPage.Value.Count.Should().Be(1);
        secondPage.Value.TotalCount.Should().Be(3);
        _listings.GetAllCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SeveralFavoritesOfTheSameListing_When_Handling_Then_TheListingIsLoadedOnceAndNothingBreaks()
    {
        var listing = Add(_okSeller, "Algebra", Now);
        Save(_me, listing, Now.AddMinutes(1));
        Save(_me, listing, Now.AddMinutes(2));

        var result = await _handler.HandleAsync(new GetMyFavoritesQuery(_me.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(2);
        result.Value.TotalCount.Should().Be(2);
    }
}
