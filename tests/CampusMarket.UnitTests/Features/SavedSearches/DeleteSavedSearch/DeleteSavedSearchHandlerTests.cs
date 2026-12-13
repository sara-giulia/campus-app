using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.SavedSearches.DeleteSavedSearch;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.SavedSearches.DeleteSavedSearch;

public class DeleteSavedSearchHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid MemberId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherMemberId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ListingId = new("33333333-3333-3333-3333-333333333333");

    private readonly FakeSavedSearchRepository _savedSearches = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly SavedSearch _search;

    public DeleteSavedSearchHandlerTests()
    {
        _search = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, "casio", null, null, null, null, Now)).Value;
        _savedSearches.Add(_search);
        _savedSearches.AddMatch(SavedSearchMatch.Create(_search.Id, ListingId, Now));
    }

    private Task<Result<Guid>> Delete(Guid memberId, Guid searchId) =>
        new DeleteSavedSearchHandler(_savedSearches, _unitOfWork)
            .HandleAsync(new DeleteSavedSearchCommand(memberId, searchId), CancellationToken.None);

    [Fact]
    public async Task Given_OwnSearch_When_Deleting_Then_RemovesItAndSavesOnce()
    {
        var result = await Delete(MemberId, _search.Id);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(_search.Id);
        _savedSearches.Searches.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_UnknownSearch_When_Deleting_Then_ReturnsNotFoundAndDoesNotSave()
    {
        var unknownId = new Guid("44444444-4444-4444-4444-444444444444");

        var result = await Delete(MemberId, unknownId);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("SavedSearch.NotFound", $"Saved search '{unknownId}' was not found.", ErrorType.NotFound));
        _savedSearches.Searches.Should().ContainSingle();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_AnotherMembersSearch_When_Deleting_Then_ReturnsNotFoundAndKeepsIt()
    {
        var result = await Delete(OtherMemberId, _search.Id);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("SavedSearch.NotFound");
        _savedSearches.Searches.Should().ContainSingle().Which.Should().BeSameAs(_search);
        _unitOfWork.SaveCount.Should().Be(0);
    }
}
