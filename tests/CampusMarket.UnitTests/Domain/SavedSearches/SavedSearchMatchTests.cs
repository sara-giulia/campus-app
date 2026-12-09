using CampusMarket.Api.Domain.SavedSearches;

namespace CampusMarket.UnitTests.Domain.SavedSearches;

public class SavedSearchMatchTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SavedSearchId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ListingId = new("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void Given_SearchAndListing_When_Creating_Then_KeepsTheValues()
    {
        var match = SavedSearchMatch.Create(SavedSearchId, ListingId, Now);

        match.Id.Should().NotBe(Guid.Empty);
        match.SavedSearchId.Should().Be(SavedSearchId);
        match.ListingId.Should().Be(ListingId);
        match.MatchedAt.Should().Be(Now);
    }

    [Fact]
    public void Given_TwoMatches_When_Creating_Then_EachGetsItsOwnId()
    {
        var first = SavedSearchMatch.Create(SavedSearchId, ListingId, Now);

        var second = SavedSearchMatch.Create(SavedSearchId, ListingId, Now);

        second.Id.Should().NotBe(first.Id);
    }
}
