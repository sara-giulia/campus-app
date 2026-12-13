using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.SavedSearches;

namespace CampusMarket.UnitTests.Features.SavedSearches;

public class SavedSearchMatcherTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid MemberId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SellerId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherSellerId = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid BuyerId = new("44444444-4444-4444-4444-444444444444");
    private static readonly IReadOnlySet<Guid> NoIds = new HashSet<Guid>();

    private static Listing Draft(string title = "Casio calculator", Guid? sellerId = null, string? description = null) =>
        Listing.Create(new Listing.NewListing(sellerId ?? SellerId, title, Category.Electronics, Condition.Good, 25m, Now, description)).Value;

    private static Listing Active(string title = "Casio calculator", Guid? sellerId = null, string? description = null)
    {
        var listing = Draft(title, sellerId, description);
        listing.Publish(Now.AddDays(30));
        return listing;
    }

    private static SavedSearch Search(string? keyword, Category? category = null) =>
        SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, keyword, category, null, null, null, Now)).Value;

    private static IReadOnlyList<Listing> CandidatesOf(Listing listing) =>
        SavedSearchMatcher.Candidates([listing], MemberId, NoIds, NoIds);

    [Fact]
    public void Given_ActiveListingOfAnotherSeller_When_TakingCandidates_Then_KeepsIt()
    {
        var listing = Active();

        var candidates = CandidatesOf(listing);

        candidates.Should().ContainSingle().Which.Should().BeSameAs(listing);
    }

    [Fact]
    public void Given_Draft_When_TakingCandidates_Then_LeavesItOut()
    {
        var candidates = CandidatesOf(Draft());

        candidates.Should().BeEmpty();
    }

    [Fact]
    public void Given_ReservedListing_When_TakingCandidates_Then_LeavesItOut()
    {
        var listing = Active();
        listing.Reserve(BuyerId, Now);

        var candidates = CandidatesOf(listing);

        candidates.Should().BeEmpty();
    }

    [Fact]
    public void Given_SoldListing_When_TakingCandidates_Then_LeavesItOut()
    {
        var listing = Active();
        var reservation = listing.Reserve(BuyerId, Now).Value;
        listing.ConfirmSale(reservation.Id, Now);

        var candidates = CandidatesOf(listing);

        listing.Status.Should().Be(ListingStatus.Sold);
        candidates.Should().BeEmpty();
    }

    [Fact]
    public void Given_ExpiredListing_When_TakingCandidates_Then_LeavesItOut()
    {
        var listing = Draft();
        listing.Publish(Now);
        listing.Expire(Now);

        var candidates = CandidatesOf(listing);

        listing.Status.Should().Be(ListingStatus.Expired);
        candidates.Should().BeEmpty();
    }

    [Fact]
    public void Given_HiddenListing_When_TakingCandidates_Then_LeavesItOut()
    {
        var listing = Active();
        listing.Hide();

        var candidates = CandidatesOf(listing);

        candidates.Should().BeEmpty();
    }

    [Fact]
    public void Given_MembersOwnListing_When_TakingCandidates_Then_LeavesItOut()
    {
        var candidates = CandidatesOf(Active(sellerId: MemberId));

        candidates.Should().BeEmpty();
    }

    [Fact]
    public void Given_ListingOfSuspendedSeller_When_TakingCandidates_Then_LeavesOnlyThatSellerOut()
    {
        var suspended = Active(sellerId: SellerId);
        var other = Active(sellerId: OtherSellerId);

        var candidates = SavedSearchMatcher.Candidates([suspended, other], MemberId, new HashSet<Guid> { SellerId }, NoIds);

        candidates.Should().ContainSingle().Which.Should().BeSameAs(other);
    }

    [Fact]
    public void Given_ListingOfBlockedSeller_When_TakingCandidates_Then_LeavesOnlyThatSellerOut()
    {
        var blocked = Active(sellerId: SellerId);
        var other = Active(sellerId: OtherSellerId);

        var candidates = SavedSearchMatcher.Candidates([blocked, other], MemberId, NoIds, new HashSet<Guid> { SellerId });

        candidates.Should().ContainSingle().Which.Should().BeSameAs(other);
    }

    [Fact]
    public void Given_KeywordWithDiacriticsAndCapitals_When_Finding_Then_FindsPlainLowerCaseTitle()
    {
        var listing = Active("calculator casio");

        var found = SavedSearchMatcher.Find(Search("CĂSIO"), [listing]);

        found.Should().ContainSingle().Which.Should().BeSameAs(listing);
    }

    [Fact]
    public void Given_PlainKeyword_When_Finding_Then_FindsTitleWithDiacriticsAndCapitals()
    {
        var listing = Active("Calculator CĂSIO");

        var found = SavedSearchMatcher.Find(Search("casio"), [listing]);

        found.Should().ContainSingle().Which.Should().BeSameAs(listing);
    }

    [Fact]
    public void Given_KeywordNotInTitle_When_Finding_Then_FindsNothing()
    {
        var found = SavedSearchMatcher.Find(Search("Texas"), [Active("Casio calculator")]);

        found.Should().BeEmpty();
    }

    [Fact]
    public void Given_KeywordOnlyInDescription_When_Finding_Then_FindsNothing()
    {
        var listing = Active("Scientific calculator", description: "A Casio, almost new.");

        var found = SavedSearchMatcher.Find(Search("casio"), [listing]);

        found.Should().BeEmpty();
    }

    [Fact]
    public void Given_SearchWithoutKeyword_When_Finding_Then_FindsEveryListingMatchingTheFilters()
    {
        var first = Active("Casio calculator");
        var second = Active("Texas Instruments");

        var found = SavedSearchMatcher.Find(Search(null, Category.Electronics), [first, second]);

        found.Should().Equal(first, second);
    }

    [Fact]
    public void Given_TitleMatchesButFilterDoesNot_When_Finding_Then_FindsNothing()
    {
        var found = SavedSearchMatcher.Find(Search("casio", Category.Notes), [Active("Casio calculator")]);

        found.Should().BeEmpty();
    }
}
