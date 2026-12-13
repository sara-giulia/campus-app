using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.SavedSearches;
using CampusMarket.Api.Features.SavedSearches.GetMySavedSearches;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.SavedSearches.GetMySavedSearches;

public class GetMySavedSearchesHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid MemberId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherMemberId = new("22222222-2222-2222-2222-222222222222");

    private static SavedSearch AddSearch(FakeSavedSearchRepository repository, Guid memberId, string keyword, DateTimeOffset createdAt)
    {
        var search = SavedSearch.Create(new SavedSearch.NewSavedSearch(memberId, keyword, Category.Electronics, Condition.Good, 5m, 50m, createdAt)).Value;
        repository.Add(search);
        return search;
    }

    [Fact]
    public async Task Given_MemberWithoutSearches_When_Listing_Then_ReturnsEmptyList()
    {
        var repository = new FakeSavedSearchRepository();
        AddSearch(repository, OtherMemberId, "casio", Now);
        var handler = new GetMySavedSearchesHandler(repository);

        var result = await handler.HandleAsync(new GetMySavedSearchesQuery(MemberId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.Count.Should().Be(0);
    }

    [Fact]
    public async Task Given_MemberSearches_When_Listing_Then_ReturnsOnlyTheirsNewestFirst()
    {
        var repository = new FakeSavedSearchRepository();
        var older = AddSearch(repository, MemberId, "casio", Now.AddDays(-2));
        var newer = AddSearch(repository, MemberId, "algebra", Now.AddDays(-1));
        AddSearch(repository, OtherMemberId, "texas", Now);
        var handler = new GetMySavedSearchesHandler(repository);

        var result = await handler.HandleAsync(new GetMySavedSearchesQuery(MemberId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().Equal(SavedSearchResponse.From(newer), SavedSearchResponse.From(older));
        result.Value.Count.Should().Be(2);
        repository.Searches.Should().HaveCount(3);
    }

    [Fact]
    public async Task Given_StoredSearch_When_Listing_Then_MapsEveryField()
    {
        var repository = new FakeSavedSearchRepository();
        var search = AddSearch(repository, MemberId, "casio", Now);
        var handler = new GetMySavedSearchesHandler(repository);

        var result = await handler.HandleAsync(new GetMySavedSearchesQuery(MemberId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Id.Should().Be(search.Id);
        item.Keyword.Should().Be("casio");
        item.Category.Should().Be(Category.Electronics);
        item.Condition.Should().Be(Condition.Good);
        item.MinPrice.Should().Be(5m);
        item.MaxPrice.Should().Be(50m);
        item.CreatedAt.Should().Be(Now);
    }
}
