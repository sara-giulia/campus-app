using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.Api.Features.Offers.AcceptOffer;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Offers.AcceptOffer;

// The buyer's active reservations are counted by the repository, not by loading every listing.
public class AcceptOfferHandlerTargetedLoadTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly Member _seller = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
    private readonly Member _buyer = Member.Create("Ana Pop", "ana@campus.ro", Now).Value;
    private readonly Member _busyBuyer = Member.Create("Dan Popa", "dan@campus.ro", Now).Value;
    private readonly FakeListingRepository _listings = new();
    private readonly FakeOfferRepository _offers = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeMemberRepository _members = new();
    private readonly AcceptOfferHandler _handler;

    public AcceptOfferHandlerTargetedLoadTests()
    {
        foreach (var m in new[] { _seller, _buyer, _busyBuyer })
            _members.Items[m.Id] = m;
        _handler = new AcceptOfferHandler(
            _offers, _listings, _members, new FakeNotificationRepository(), _unitOfWork, new FixedTimeProvider(Now.AddHours(1)));
    }

    private Listing NewListing(string title)
    {
        var listing = Listing.Create(new Listing.NewListing(_seller.Id, title, Category.Textbook, Condition.Good, 100m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    [Fact]
    public async Task Given_OtherBuyerHoldsThreeReservationsAndBuyerOne_When_SellerAccepts_Then_OnlyTheBuyersCountAndSucceeds()
    {
        for (var i = 0; i < 3; i++)
            NewListing($"Held by Dan {i}").Reserve(_busyBuyer.Id, Now);
        NewListing("Held by Ana").Reserve(_buyer.Id, Now);
        var target = NewListing("Algebra");
        var offer = Offer.Make(target, _buyer.Id, 90m, Now).Value;
        _offers.Add(offer);

        var result = await _handler.HandleAsync(new AcceptOfferCommand(_seller.Id, offer.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        target.Status.Should().Be(ListingStatus.Reserved);
        _listings.GetAllCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_BuyerWithThreeActiveReservations_When_SellerAccepts_Then_FailsWithoutLoadingEveryListing()
    {
        for (var i = 0; i < 3; i++)
            NewListing($"Held by Ana {i}").Reserve(_buyer.Id, Now);
        var target = NewListing("Algebra");
        var offer = Offer.Make(target, _buyer.Id, 90m, Now).Value;
        _offers.Add(offer);

        var result = await _handler.HandleAsync(new AcceptOfferCommand(_seller.Id, offer.Id), CancellationToken.None);

        result.Error.Code.Should().Be("Offer.BuyerReservationLimit");
        target.Status.Should().Be(ListingStatus.Active);
        _listings.GetAllCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(0);
    }
}
