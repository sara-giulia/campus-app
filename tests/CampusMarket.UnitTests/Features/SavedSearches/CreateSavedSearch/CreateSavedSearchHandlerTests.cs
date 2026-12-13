using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.SavedSearches;
using CampusMarket.Api.Features.SavedSearches.CreateSavedSearch;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.SavedSearches.CreateSavedSearch;

public class CreateSavedSearchHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("99999999-9999-9999-9999-999999999999");

    private readonly FakeSavedSearchRepository _savedSearches = new();
    private readonly FakeListingRepository _listings = new();
    private readonly FakeMemberRepository _members = new();
    private readonly FakeMemberBlockRepository _blocks = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly CreateSavedSearchHandler _handler;
    private readonly Member _member;
    private readonly Member _seller;

    public CreateSavedSearchHandlerTests()
    {
        _member = AddMember("Ana Pop", "ana@student.ro");
        _seller = AddMember("Ion Ionescu", "ion@student.ro");
        _handler = new CreateSavedSearchHandler(_savedSearches, _listings, _members, _blocks, _unitOfWork, new FixedTimeProvider(Now));
    }

    private Member AddMember(string name, string email)
    {
        var member = Member.Create(name, email, Now.AddDays(-10)).Value;
        _members.Items[member.Id] = member;
        return member;
    }

    private Listing AddListing(Guid sellerId, string title = "Casio calculator", Category category = Category.Electronics, bool publish = true)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, title, category, Condition.Good, 25m, Now.AddHours(-1))).Value;
        if (publish)
            listing.Publish(Now.AddDays(30));
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private void SeedSearches(Guid memberId, int count)
    {
        foreach (var price in Enumerable.Range(1, count))
            _savedSearches.Add(SavedSearch.Create(new SavedSearch.NewSavedSearch(memberId, null, null, null, price, null, Now.AddMinutes(-price))).Value);
    }

    private Task<Result<SavedSearchResponse>> Save(string? keyword = "casio", Category? category = null, decimal? minPrice = null, Guid? memberId = null) =>
        _handler.HandleAsync(
            new CreateSavedSearchCommand(memberId ?? _member.Id, keyword, category, null, minPrice, null),
            CancellationToken.None);

    [Fact]
    public async Task Given_ValidCriteria_When_Saving_Then_StoresSearchAndReturnsIt()
    {
        var result = await Save("  Casio  ", Category.Electronics, 10m);

        result.IsSuccess.Should().BeTrue();
        var stored = _savedSearches.Searches.Should().ContainSingle().Subject;
        result.Value.Should().Be(new SavedSearchResponse(stored.Id, "Casio", Category.Electronics, null, 10m, null, Now));
        stored.MemberId.Should().Be(_member.Id);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_NoCriteria_When_Saving_Then_ReturnsDomainErrorWithoutTouchingRepositories()
    {
        var result = await Save(keyword: null);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("SavedSearch.NoCriteria");
        _members.GetByIdCount.Should().Be(0);
        _savedSearches.Searches.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_EmptyMemberId_When_Saving_Then_ReturnsMemberEmpty()
    {
        var result = await Save(memberId: Guid.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("SavedSearch.MemberEmpty");
        _members.GetByIdCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownMember_When_Saving_Then_ReturnsMemberNotFound()
    {
        var unknownId = new Guid("55555555-5555-5555-5555-555555555555");

        var result = await Save(memberId: unknownId);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("Member.NotFound", $"Member '{unknownId}' was not found.", ErrorType.NotFound));
        _savedSearches.Searches.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SearchWithSameCriteriaInOtherCase_When_Saving_Then_ReturnsAlreadyExists()
    {
        _savedSearches.Add(SavedSearch.Create(new SavedSearch.NewSavedSearch(_member.Id, "CASIO", null, null, null, null, Now.AddDays(-1))).Value);

        var result = await Save("casio");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "SavedSearch.AlreadyExists", "You already saved a search with these criteria.", ErrorType.Conflict));
        _savedSearches.Searches.Should().ContainSingle();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SameSearchOfAnotherMember_When_Saving_Then_SavesIt()
    {
        _savedSearches.Add(SavedSearch.Create(new SavedSearch.NewSavedSearch(_seller.Id, "casio", null, null, null, null, Now.AddDays(-1))).Value);

        var result = await Save("casio");

        result.IsSuccess.Should().BeTrue();
        _savedSearches.Searches.Should().HaveCount(2);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_DuplicateAtTheLimit_When_Saving_Then_ReturnsAlreadyExistsBeforeLimit()
    {
        SeedSearches(_member.Id, SavedSearch.MaxPerMember);

        var result = await Save(keyword: null, minPrice: 1m);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("SavedSearch.AlreadyExists");
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_TwentySearches_When_SavingANewOne_Then_ReturnsLimitReached()
    {
        SeedSearches(_member.Id, SavedSearch.MaxPerMember);

        var result = await Save("casio");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "SavedSearch.LimitReached", "You can keep at most 20 saved searches. Delete one first.", ErrorType.Validation));
        _savedSearches.Searches.Should().HaveCount(SavedSearch.MaxPerMember);
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NineteenSearches_When_SavingANewOne_Then_SavesIt()
    {
        SeedSearches(_member.Id, SavedSearch.MaxPerMember - 1);

        var result = await Save("casio");

        result.IsSuccess.Should().BeTrue();
        _savedSearches.Searches.Should().HaveCount(SavedSearch.MaxPerMember);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_MatchingActiveListing_When_Saving_Then_RecordsItAsAlreadyMatched()
    {
        var listing = AddListing(_seller.Id);

        var result = await Save("casio");

        result.IsSuccess.Should().BeTrue();
        var match = _savedSearches.Matches.Should().ContainSingle().Subject;
        match.SavedSearchId.Should().Be(result.Value.Id);
        match.ListingId.Should().Be(listing.Id);
        match.MatchedAt.Should().Be(Now);
    }

    [Fact]
    public async Task Given_ListingsTheMemberWouldNotSee_When_Saving_Then_RecordsNoneOfThem()
    {
        var suspended = AddMember("Dan Suspendat", "dan@student.ro");
        suspended.Suspend(AdminId, "Spam", null, Now.AddHours(-1));
        var blocked = AddMember("Eva Blocata", "eva@student.ro");
        _blocks.Add(MemberBlock.Create(_member.Id, blocked.Id, Now.AddDays(-1)).Value);
        AddListing(_member.Id);
        AddListing(suspended.Id);
        AddListing(blocked.Id);
        AddListing(_seller.Id, publish: false);
        AddListing(_seller.Id, "Texas Instruments");
        var visible = AddListing(_seller.Id, "Calculator CASIO");

        var result = await Save("casio");

        result.IsSuccess.Should().BeTrue();
        _savedSearches.Matches.Should().ContainSingle().Which.ListingId.Should().Be(visible.Id);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ListingOutsideTheFilters_When_Saving_Then_RecordsNoMatch()
    {
        AddListing(_seller.Id, category: Category.Notes);

        var result = await Save("casio", Category.Electronics);

        result.IsSuccess.Should().BeTrue();
        _savedSearches.Matches.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(1);
    }
}
