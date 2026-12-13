using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Offers.MakeOffer;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Offers.MakeOffer;

public class MakeOfferHandlerSuspendedTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly Member _seller = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
    private readonly Member _buyer = Member.Create("Ana Pop", "ana@campus.ro", Now).Value;
    private readonly Member _otherSeller = Member.Create("Dan Popa", "dan@campus.ro", Now).Value;
    private readonly Listing _listing;
    private readonly FakeOfferRepository _offers = new();
    private readonly FakeConversationRepository _conversations = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly MovableTimeProvider _clock = new(Now);
    private readonly MakeOfferHandler _handler;

    public MakeOfferHandlerSuspendedTests()
    {
        _listing = Listing.Create(new Listing.NewListing(_seller.Id, "Algebra book", Category.Textbook, Condition.Good, 150m, Now)).Value;
        _listing.Publish(Now.AddDays(30));
        var listings = new FakeListingRepository();
        listings.Items[_listing.Id] = _listing;
        var members = new FakeMemberRepository();
        members.Items[_seller.Id] = _seller;
        members.Items[_buyer.Id] = _buyer;
        members.Items[_otherSeller.Id] = _otherSeller;
        _handler = new MakeOfferHandler(listings, members, _offers, _conversations, _notifications,
            new FakeMemberBlockRepository(), _unitOfWork, _clock);
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_MakingOffer_Then_ReturnsListingNotFoundAndSavesNothing()
    {
        _seller.Suspend(AdminId, "Scam", Now.AddDays(1), Now);

        var result = await _handler.HandleAsync(new MakeOfferCommand(_buyer.Id, _listing.Id, 120m), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{_listing.Id}' was not found.");
        _offers.Items.Should().BeEmpty();
        _conversations.Items.Should().BeEmpty();
        _notifications.Items.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SuspendedSellerAndUnknownBuyer_When_MakingOffer_Then_ReturnsListingNotFoundFirst()
    {
        _seller.Suspend(AdminId, "Scam", null, Now);

        var result = await _handler.HandleAsync(new MakeOfferCommand(Guid.NewGuid(), _listing.Id, 120m), CancellationToken.None);

        result.Error.Code.Should().Be("Listing.NotFound");
    }

    [Fact]
    public async Task Given_SuspensionOver_When_MakingOffer_Then_Succeeds()
    {
        _seller.Suspend(AdminId, "Scam", Now.AddDays(1), Now);
        _clock.Now = Now.AddDays(1);

        var result = await _handler.HandleAsync(new MakeOfferCommand(_buyer.Id, _listing.Id, 120m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _offers.Items.Should().ContainSingle();
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_AnotherSellerSuspended_When_MakingOffer_Then_Succeeds()
    {
        _otherSeller.Suspend(AdminId, "Scam", null, Now);

        var result = await _handler.HandleAsync(new MakeOfferCommand(_buyer.Id, _listing.Id, 120m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _offers.Items.Should().ContainSingle();
    }
}
