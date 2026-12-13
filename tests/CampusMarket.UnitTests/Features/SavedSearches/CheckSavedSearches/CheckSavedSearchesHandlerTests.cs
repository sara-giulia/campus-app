using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.SavedSearches.CheckSavedSearches;

public class CheckSavedSearchesHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("99999999-9999-9999-9999-999999999999");

    private readonly FakeSavedSearchRepository _savedSearches = new();
    private readonly FakeListingRepository _listings = new();
    private readonly FakeMemberRepository _members = new();
    private readonly FakeMemberBlockRepository _blocks = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly PushContext _push = new();
    private readonly CheckSavedSearchesHandler _handler;
    private readonly Member _ana;
    private readonly Member _bogdan;
    private readonly Member _seller;

    public CheckSavedSearchesHandlerTests()
    {
        _ana = AddMember("Ana Pop", "ana@student.ro");
        _bogdan = AddMember("Bogdan Popa", "bogdan@student.ro");
        _seller = AddMember("Ion Ionescu", "ion@student.ro");
        _push.Subscribe(_ana.Id, "ana");
        _push.Subscribe(_bogdan.Id, "bogdan");
        _handler = new CheckSavedSearchesHandler(
            _savedSearches, _listings, _members, _blocks, _notifications, _unitOfWork, _push.Notifier, new FixedTimeProvider(Now));
    }

    private Member AddMember(string name, string email)
    {
        var member = Member.Create(name, email, Now.AddDays(-10)).Value;
        _members.Items[member.Id] = member;
        return member;
    }

    private Listing AddListing(string title = "Casio calculator", Guid? sellerId = null)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId ?? _seller.Id, title, Category.Electronics, Condition.Good, 25m, Now.AddHours(-1))).Value;
        listing.Publish(Now.AddDays(30));
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private SavedSearch AddSearch(Guid memberId, string? keyword = "casio", Category? category = null)
    {
        var search = SavedSearch.Create(new SavedSearch.NewSavedSearch(memberId, keyword, category, null, null, null, Now.AddDays(-1))).Value;
        _savedSearches.Add(search);
        return search;
    }

    private Task<Result<int>> Check() => _handler.HandleAsync(new CheckSavedSearchesCommand(), CancellationToken.None);

    private void AssertNothingSent()
    {
        _savedSearches.Matches.Should().BeEmpty();
        _notifications.Items.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(0);
        _push.Sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoSavedSearches_When_Checking_Then_ReturnsZeroWithoutCommitOrPush()
    {
        AddListing();

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        _savedSearches.GetAllCount.Should().Be(1);
        AssertNothingSent();
    }

    [Fact]
    public async Task Given_OnlySearchesOfSuspendedMember_When_Checking_Then_SkipsThem()
    {
        AddSearch(_ana.Id);
        AddListing();
        _ana.Suspend(AdminId, "Spam", null, Now.AddHours(-1));

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        AssertNothingSent();
    }

    [Fact]
    public async Task Given_SuspensionThatEnded_When_Checking_Then_ChecksTheSearchAgain()
    {
        AddSearch(_ana.Id);
        AddListing();
        _ana.Suspend(AdminId, "Spam", Now.AddMinutes(-1), Now.AddDays(-1));

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
    }

    [Fact]
    public async Task Given_NewMatchingListing_When_Checking_Then_RecordsMatchAndNotifiesOnce()
    {
        var search = AddSearch(_ana.Id);
        var listing = AddListing("Calculator CĂSIO");

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        var match = _savedSearches.Matches.Should().ContainSingle().Subject;
        match.SavedSearchId.Should().Be(search.Id);
        match.ListingId.Should().Be(listing.Id);
        match.MatchedAt.Should().Be(Now);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_NewMatchingListing_When_Checking_Then_WritesTheNotification()
    {
        AddSearch(_ana.Id);
        var listing = AddListing("Calculator CĂSIO");

        await Check();

        var notification = _notifications.Items.Should().ContainSingle().Subject;
        notification.MemberId.Should().Be(_ana.Id);
        notification.Type.Should().Be(NotificationType.SavedSearchMatch);
        notification.Message.Should().Be("New listing for your saved search: Calculator CĂSIO");
        notification.ListingId.Should().Be(listing.Id);
        notification.CreatedAt.Should().Be(Now);
    }

    [Fact]
    public async Task Given_OneNewListing_When_Checking_Then_PushesTheListing()
    {
        AddSearch(_ana.Id);
        var listing = AddListing("Calculator CĂSIO");

        await Check();

        var sent = _push.Sender.Sent.Should().ContainSingle().Subject;
        sent.MemberId.Should().Be(_ana.Id);
        sent.Payload.Should().Be(new PushPayload("Anunț nou pentru căutarea ta", "Calculator CĂSIO", $"/listings/{listing.Id}"));
    }

    [Fact]
    public async Task Given_TwoNewListings_When_Checking_Then_PushesOneSummary()
    {
        AddSearch(_ana.Id);
        AddListing("Casio fx-82");
        AddListing("Casio fx-991");

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(2);
        _notifications.Items.Should().HaveCount(2);
        _push.Sender.Sent.Should().ContainSingle().Which.Payload.Should().Be(new PushPayload(
            "Anunțuri noi pentru căutările tale", "2 anunțuri noi se potrivesc căutărilor salvate.", "/notifications"));
    }

    [Fact]
    public async Task Given_ListingFoundByTwoSearchesOfOneMember_When_Checking_Then_RecordsBothMatchesButNotifiesOnce()
    {
        var byKeyword = AddSearch(_ana.Id);
        var byCategory = AddSearch(_ana.Id, null, Category.Electronics);
        AddListing();

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        _savedSearches.Matches.Select(m => m.SavedSearchId).Should().BeEquivalentTo([byKeyword.Id, byCategory.Id]);
        _notifications.Items.Should().ContainSingle();
        _push.Sender.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_ListingAlreadyMatched_When_Checking_Then_ReturnsZeroWithoutCommitOrPush()
    {
        var search = AddSearch(_ana.Id);
        var listing = AddListing();
        _savedSearches.AddMatch(SavedSearchMatch.Create(search.Id, listing.Id, Now.AddHours(-1)));

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        _savedSearches.Matches.Should().ContainSingle();
        _notifications.Items.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(0);
        _push.Sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OneListingMatchedBeforeAndOneNew_When_Checking_Then_AnnouncesOnlyTheNewOne()
    {
        var search = AddSearch(_ana.Id);
        var old = AddListing("Casio vechi");
        _savedSearches.AddMatch(SavedSearchMatch.Create(search.Id, old.Id, Now.AddHours(-1)));
        var fresh = AddListing("Casio nou");

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        _notifications.Items.Should().ContainSingle().Which.ListingId.Should().Be(fresh.Id);
    }

    [Fact]
    public async Task Given_SuccessfulRun_When_CheckingAgain_Then_ReturnsZero()
    {
        AddSearch(_ana.Id);
        AddListing();
        await Check();

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        _notifications.Items.Should().ContainSingle();
        _unitOfWork.SaveCount.Should().Be(1);
        _push.Sender.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_SearchesButNoMatchingListing_When_Checking_Then_ReturnsZeroWithoutCommitOrPush()
    {
        AddSearch(_ana.Id);
        AddListing("Texas Instruments");
        AddListing("Casio calculator", _ana.Id);

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        AssertNothingSent();
    }

    [Fact]
    public async Task Given_ListingOfSuspendedSeller_When_Checking_Then_DoesNotAnnounceIt()
    {
        AddSearch(_ana.Id);
        AddListing();
        _seller.Suspend(AdminId, "Spam", null, Now.AddHours(-1));

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        AssertNothingSent();
    }

    [Fact]
    public async Task Given_TwoMembersFindingTheSameListing_When_Checking_Then_EachGetsTheirOwnNotificationAndPush()
    {
        AddSearch(_ana.Id);
        AddSearch(_bogdan.Id, "calculator");
        AddListing();

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(2);
        _notifications.Items.Select(n => n.MemberId).Should().BeEquivalentTo([_ana.Id, _bogdan.Id]);
        _push.Sender.Sent.Select(s => s.MemberId).Should().BeEquivalentTo([_ana.Id, _bogdan.Id]);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_SellerBlockedByOneMember_When_Checking_Then_AnnouncesTheListingOnlyToTheOther()
    {
        AddSearch(_ana.Id);
        AddSearch(_bogdan.Id);
        AddListing();
        _blocks.Add(MemberBlock.Create(_ana.Id, _seller.Id, Now.AddDays(-1)).Value);

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        _notifications.Items.Should().ContainSingle().Which.MemberId.Should().Be(_bogdan.Id);
        _push.Sender.Sent.Should().ContainSingle().Which.MemberId.Should().Be(_bogdan.Id);
    }

    [Fact]
    public async Task Given_PushFails_When_Checking_Then_StillReturnsTheNotificationCount()
    {
        AddSearch(_ana.Id);
        AddListing();
        _push.Sender.Throw = new HttpRequestException("push service down");

        var result = await Check();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        _notifications.Items.Should().ContainSingle();
        _unitOfWork.SaveCount.Should().Be(1);
    }
}
