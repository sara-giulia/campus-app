using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Favorites;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.WeeklyDigest.SendWeeklyDigests;

public class SendWeeklyDigestsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 8, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset PeriodStart = Now.AddDays(-7);
    private static readonly Guid AdminId = new("99999999-9999-9999-9999-999999999999");
    private const string BaseUrl = "https://campus.example";

    private readonly FakeMemberRepository _members = new();
    private readonly FakeFavoriteRepository _favorites = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeOfferRepository _offers = new();
    private readonly FakeListingRepository _listings = new();
    private readonly FakeMemberBlockRepository _blocks = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeEmailSender _email = new();
    private readonly FakeLogger<SendWeeklyDigestsHandler> _logger = new();
    private readonly SendWeeklyDigestsHandler _handler;
    private readonly Member _ana;
    private readonly Member _bogdan;
    private readonly Member _seller;

    public SendWeeklyDigestsHandlerTests()
    {
        _ana = AddMember("Ana Pop", "ana@student.ro");
        _bogdan = AddMember("Bogdan Popa", "bogdan@student.ro");
        _seller = AddMember("Ion Ionescu", "ion@student.ro");
        _handler = new SendWeeklyDigestsHandler(
            _members, _favorites, _notifications, _offers, _listings, _blocks, _unitOfWork, _email,
            Options.Create(new FrontendOptions { BaseUrl = BaseUrl }), new FixedTimeProvider(Now), _logger);
    }

    private Member AddMember(string name, string email)
    {
        var member = Member.Create(name, email, Now.AddDays(-30)).Value;
        _members.Items[member.Id] = member;
        return member;
    }

    private static void OptIn(Member member, DateTimeOffset? from = null) => member.SetWeeklyDigest(true, from ?? PeriodStart);

    private Listing AddListing(string title = "Casio calculator", decimal price = 25m)
    {
        var listing = Listing.Create(new Listing.NewListing(_seller.Id, title, Category.Electronics, Condition.Good, price, Now.AddDays(-10))).Value;
        listing.Publish(Now.AddDays(30));
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private static void ChangePrice(Listing listing, decimal price) =>
        listing.UpdateDetails(new Listing.ListingEdits(listing.Title, listing.Category, listing.Condition, price));

    private Favorite AddFavorite(Member member, Listing listing)
    {
        var favorite = Favorite.Create(member.Id, listing, PeriodStart.AddDays(-1)).Value;
        _favorites.Items.Add(favorite);
        return favorite;
    }

    private void AddNotification(Member member, Listing listing, DateTimeOffset createdAt, NotificationType type = NotificationType.SavedSearchMatch) =>
        _notifications.Add(Notification.Create(member.Id, type, $"New listing for your saved search: {listing.Title}", listing.Id, createdAt).Value);

    private void AddLostOffer(Member buyer, Listing listing, decimal amount, DateTimeOffset rejectedAt)
    {
        var offer = Offer.Make(listing, buyer.Id, amount, rejectedAt.AddHours(-1)).Value;
        offer.Reject(_seller.Id, rejectedAt);
        _offers.Add(offer);
    }

    // Ana opted in a week ago and the price of one of her favorites went from 25 to 20.
    private (Favorite Favorite, Listing Listing) ArrangeChangedFavoriteOfAna()
    {
        OptIn(_ana);
        var listing = AddListing();
        var favorite = AddFavorite(_ana, listing);
        ChangePrice(listing, 20m);
        return (favorite, listing);
    }

    private static WeeklyDigestContent ContentFor(
        Member member,
        IReadOnlyList<DigestPriceChange>? priceChanges = null,
        IReadOnlyList<DigestListing>? newListings = null,
        IReadOnlyList<DigestLostOffer>? lostOffers = null) =>
        new(member.Name, priceChanges ?? [], newListings ?? [], lostOffers ?? []);

    private Task<Result<int>> Send() => _handler.HandleAsync(new SendWeeklyDigestsCommand(), CancellationToken.None);

    private void AssertSingleEmail(Member member, WeeklyDigestContent content)
    {
        var email = _email.Items.Should().ContainSingle().Subject;
        email.To.Should().Be(member.Email.Value);
        email.Subject.Should().Be(WeeklyDigestEmail.Subject);
        email.Body.Should().Be(WeeklyDigestEmail.Text(content, BaseUrl));
        email.Html.Should().Be(WeeklyDigestEmail.Html(content, BaseUrl));
    }

    private async Task AssertSentNothingAsync()
    {
        var result = await Send();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        _email.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoMemberDue_When_Sending_Then_ReturnsZeroWithoutCommitOrEmail()
    {
        var (favorite, _) = ArrangeChangedFavoriteOfAna();
        OptIn(_bogdan, Now.AddDays(-7).AddTicks(1));
        _ana.SetWeeklyDigest(false, Now.AddDays(-1));

        await AssertSentNothingAsync();

        _unitOfWork.SaveCount.Should().Be(0);
        _members.UpdateCount.Should().Be(0);
        _bogdan.DigestPeriodStart.Should().Be(Now.AddDays(-7).AddTicks(1));
        favorite.KnownPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_AllDueMembersSuspended_When_Sending_Then_ReturnsZeroAndChangesNothing()
    {
        var (favorite, _) = ArrangeChangedFavoriteOfAna();
        _ana.Suspend(AdminId, "Spam", null, Now.AddHours(-1));

        await AssertSentNothingAsync();

        _unitOfWork.SaveCount.Should().Be(0);
        _members.UpdateCount.Should().Be(0);
        _ana.DigestPeriodStart.Should().Be(PeriodStart);
        favorite.KnownPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_TwoDueMembersOneWithNews_When_Sending_Then_EmailsOnlyTheOneWithNews()
    {
        var (_, listing) = ArrangeChangedFavoriteOfAna();
        OptIn(_bogdan);

        var result = await Send();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        AssertSingleEmail(_ana, ContentFor(_ana, priceChanges: [new DigestPriceChange(listing.Id, "Casio calculator", 25m, 20m)]));
    }

    [Fact]
    public async Task Given_TwoDueMembersOneWithNews_When_Sending_Then_StartsBothPeriodsAndSavesOnce()
    {
        ArrangeChangedFavoriteOfAna();
        OptIn(_bogdan);

        await Send();

        _ana.DigestPeriodStart.Should().Be(Now);
        _bogdan.DigestPeriodStart.Should().Be(Now);
        _members.UpdateCount.Should().Be(2);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_TwoDueMembersWithNews_When_Sending_Then_ReturnsTwo()
    {
        var listing = AddListing();
        OptIn(_ana);
        OptIn(_bogdan);
        AddFavorite(_ana, listing);
        AddFavorite(_bogdan, listing);
        ChangePrice(listing, 20m);

        var result = await Send();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(2);
        _email.Items.Select(e => e.To).Should().BeEquivalentTo(["ana@student.ro", "bogdan@student.ro"]);
    }

    [Fact]
    public async Task Given_OneDueMemberSuspended_When_Sending_Then_SkipsHimAndKeepsHisPeriod()
    {
        var listing = AddListing();
        OptIn(_ana);
        OptIn(_bogdan);
        AddFavorite(_ana, listing);
        var bogdanFavorite = AddFavorite(_bogdan, listing);
        ChangePrice(listing, 20m);
        _bogdan.Suspend(AdminId, "Spam", Now.AddDays(1), Now.AddHours(-1));

        var result = await Send();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        _email.Items.Should().ContainSingle().Which.To.Should().Be("ana@student.ro");
        _bogdan.DigestPeriodStart.Should().Be(PeriodStart);
        bogdanFavorite.KnownPrice.Should().Be(25m);
        _members.UpdateCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_FavoriteWithNewPrice_When_Sending_Then_RemembersTheNewPrice()
    {
        var (favorite, _) = ArrangeChangedFavoriteOfAna();

        await Send();

        favorite.KnownPrice.Should().Be(20m);
    }

    [Fact]
    public async Task Given_NothingToTell_When_Sending_Then_StartsNextPeriodWithoutEmail()
    {
        OptIn(_ana);
        var favorite = AddFavorite(_ana, AddListing());

        await AssertSentNothingAsync();

        _ana.DigestPeriodStart.Should().Be(Now);
        _unitOfWork.SaveCount.Should().Be(1);
        favorite.KnownPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_FavoriteOfReservedListing_When_Sending_Then_IsNotComparedAndKeepsKnownPrice()
    {
        var (favorite, listing) = ArrangeChangedFavoriteOfAna();
        listing.Reserve(_bogdan.Id, Now.AddDays(-1));

        await AssertSentNothingAsync();

        favorite.KnownPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_FavoriteOfSoldListing_When_Sending_Then_IsNotComparedAndKeepsKnownPrice()
    {
        var (favorite, listing) = ArrangeChangedFavoriteOfAna();
        var reservation = listing.Reserve(_bogdan.Id, Now.AddDays(-2)).Value;
        listing.ConfirmSale(reservation.Id, Now.AddDays(-1));

        await AssertSentNothingAsync();

        favorite.KnownPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_FavoriteOfHiddenListing_When_Sending_Then_IsNotComparedAndKeepsKnownPrice()
    {
        var (favorite, listing) = ArrangeChangedFavoriteOfAna();
        listing.Hide();

        await AssertSentNothingAsync();

        favorite.KnownPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_FavoriteOfDeletedListing_When_Sending_Then_IsNotComparedAndKeepsKnownPrice()
    {
        var (favorite, listing) = ArrangeChangedFavoriteOfAna();
        _listings.Items.Remove(listing.Id);

        await AssertSentNothingAsync();

        favorite.KnownPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_FavoriteOfSuspendedSeller_When_Sending_Then_IsNotComparedAndKeepsKnownPrice()
    {
        var (favorite, _) = ArrangeChangedFavoriteOfAna();
        _seller.Suspend(AdminId, "Spam", null, Now.AddHours(-1));

        await AssertSentNothingAsync();

        favorite.KnownPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_FavoriteOfSellerBlockedByMember_When_Sending_Then_IsNotComparedAndKeepsKnownPrice()
    {
        var (favorite, _) = ArrangeChangedFavoriteOfAna();
        _blocks.Add(MemberBlock.Create(_ana.Id, _seller.Id, Now.AddDays(-1)).Value);

        await AssertSentNothingAsync();

        favorite.KnownPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_SellerBlockedByAnotherMember_When_Sending_Then_TheMemberStillGetsThePriceChange()
    {
        var (_, listing) = ArrangeChangedFavoriteOfAna();
        _blocks.Add(MemberBlock.Create(_bogdan.Id, _seller.Id, Now.AddDays(-1)).Value);

        var result = await Send();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        AssertSingleEmail(_ana, ContentFor(_ana, priceChanges: [new DigestPriceChange(listing.Id, "Casio calculator", 25m, 20m)]));
    }

    [Fact]
    public async Task Given_SavedSearchMatchesInThePeriod_When_Sending_Then_ListsThemNewestFirst()
    {
        OptIn(_ana);
        var older = AddListing("Casio fx-82", 30m);
        var newer = AddListing("Casio fx-991", 45.5m);
        AddNotification(_ana, older, PeriodStart.AddDays(1));
        AddNotification(_ana, newer, PeriodStart.AddDays(2));

        var result = await Send();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        AssertSingleEmail(_ana, ContentFor(_ana, newListings:
        [
            new DigestListing(newer.Id, "Casio fx-991", 45.5m),
            new DigestListing(older.Id, "Casio fx-82", 30m)
        ]));
    }

    [Fact]
    public async Task Given_SavedSearchMatchBeforeThePeriod_When_Sending_Then_IsNotListed()
    {
        OptIn(_ana);
        AddNotification(_ana, AddListing(), PeriodStart.AddTicks(-1));

        await AssertSentNothingAsync();
    }

    [Fact]
    public async Task Given_NotificationOfAnotherType_When_Sending_Then_IsNotListed()
    {
        OptIn(_ana);
        AddNotification(_ana, AddListing(), PeriodStart.AddDays(1), NotificationType.ListingSold);

        await AssertSentNothingAsync();
    }

    [Fact]
    public async Task Given_SavedSearchMatchOfReservedListing_When_Sending_Then_IsNotListed()
    {
        OptIn(_ana);
        var listing = AddListing();
        AddNotification(_ana, listing, PeriodStart.AddDays(1));
        listing.Reserve(_bogdan.Id, PeriodStart.AddDays(2));

        await AssertSentNothingAsync();
    }

    [Fact]
    public async Task Given_SavedSearchMatchOfDeletedListing_When_Sending_Then_IsNotListed()
    {
        OptIn(_ana);
        var listing = AddListing();
        AddNotification(_ana, listing, PeriodStart.AddDays(1));
        _listings.Items.Remove(listing.Id);

        await AssertSentNothingAsync();
    }

    [Fact]
    public async Task Given_OfferRejectedInThePeriod_When_Sending_Then_ListsItEvenIfTheListingIsReservedNow()
    {
        OptIn(_ana);
        var listing = AddListing();
        AddLostOffer(_ana, listing, 15m, PeriodStart.AddDays(1));
        listing.Reserve(_bogdan.Id, PeriodStart.AddDays(2));

        var result = await Send();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        AssertSingleEmail(_ana, ContentFor(_ana, lostOffers: [new DigestLostOffer(listing.Id, "Casio calculator", 15m)]));
    }

    [Fact]
    public async Task Given_OfferRejectedBeforeThePeriod_When_Sending_Then_IsNotListed()
    {
        OptIn(_ana);
        AddLostOffer(_ana, AddListing(), 15m, PeriodStart.AddTicks(-1));

        await AssertSentNothingAsync();
    }

    [Fact]
    public async Task Given_RejectedOfferOfDeletedListing_When_Sending_Then_IsNotListed()
    {
        OptIn(_ana);
        var listing = AddListing();
        AddLostOffer(_ana, listing, 15m, PeriodStart.AddDays(1));
        _listings.Items.Remove(listing.Id);

        await AssertSentNothingAsync();
    }

    [Fact]
    public async Task Given_NewsOfEveryKind_When_Sending_Then_OneEmailHasTheThreeSections()
    {
        var (_, changed) = ArrangeChangedFavoriteOfAna();
        var match = AddListing("Casio fx-991", 45m);
        AddNotification(_ana, match, PeriodStart.AddDays(1));
        var lost = AddListing("Lab coat", 40m);
        AddLostOffer(_ana, lost, 30m, PeriodStart.AddDays(2));

        var result = await Send();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        AssertSingleEmail(_ana, ContentFor(
            _ana,
            [new DigestPriceChange(changed.Id, "Casio calculator", 25m, 20m)],
            [new DigestListing(match.Id, "Casio fx-991", 45m)],
            [new DigestLostOffer(lost.Id, "Lab coat", 30m)]));
    }

    [Fact]
    public async Task Given_EmailFailsForOneMember_When_Sending_Then_LogsWarningAndStillSendsTheOthers()
    {
        var listing = AddListing();
        OptIn(_ana);
        OptIn(_bogdan);
        AddFavorite(_ana, listing);
        AddFavorite(_bogdan, listing);
        ChangePrice(listing, 20m);
        _email.ThrowOnSend = new InvalidOperationException("SMTP down");
        _email.ThrowOnlyTo = "ana@student.ro";

        var result = await Send();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        _email.Items.Should().ContainSingle().Which.To.Should().Be("bogdan@student.ro");
        _logger.Entries.Should().Equal(new FakeLogger<SendWeeklyDigestsHandler>.LogEntry(
            LogLevel.Warning, $"Weekly digest email for member {_ana.Id} could not be sent."));
        _ana.DigestPeriodStart.Should().Be(Now);
    }

    [Fact]
    public async Task Given_SendingIsCancelled_When_Sending_Then_TheCancellationIsNotCaught()
    {
        ArrangeChangedFavoriteOfAna();
        _email.ThrowOnSend = new OperationCanceledException();

        Func<Task> act = Send;

        await act.Should().ThrowAsync<OperationCanceledException>();
        _logger.Entries.Should().BeEmpty();
    }
}
