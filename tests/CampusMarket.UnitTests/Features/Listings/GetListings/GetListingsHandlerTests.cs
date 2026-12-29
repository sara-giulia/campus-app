using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.GetListings;

public class GetListingsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static GetListingsHandler BuildHandler(
        FakeListingRepository repository, FakeSemanticSearch? semanticSearch = null,
        FakeMemberRepository? members = null, TimeProvider? timeProvider = null) =>
        new(repository, semanticSearch ?? new FakeSemanticSearch(), new FakeMemberBlockRepository(),
            members ?? new FakeMemberRepository(), new FakeListingTranslationRepository(),
            timeProvider ?? new FixedTimeProvider(Now));

    private static ListingSearchFilter NoFilter() => new(new HashSet<Guid>());

    [Fact]
    public async Task Given_EmptyRepository_When_Handling_Then_ReturnsEmptyList()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery();

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.Count.Should().Be(0);
        repository.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RepositoryWithTwoListings_When_Handling_Then_ReturnsThemAndLeavesRepositoryUnchanged()
    {
        var first = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        var second = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Lab coat", Category.LabEquipment, Condition.New, 60m, Now)).Value;
        first.Publish(Now.AddDays(30));
        second.Publish(Now.AddDays(30));
        var repository = new FakeListingRepository();
        repository.Items[first.Id] = first;
        repository.Items[second.Id] = second;
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery();

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Count.Should().Be(2);
        result.Value.Items.Should().HaveCount(2);
        result.Value.Items.Select(i => i.Id).Should().BeEquivalentTo(new[] { first.Id, second.Id });
        repository.Items.Should().HaveCount(2);
        repository.Items.Should().ContainKey(first.Id);
        repository.Items.Should().ContainKey(second.Id);
    }

    [Fact]
    public async Task Given_PageFromTheRepository_When_Handling_Then_KeepsItsOrderAndTotalAndMapsEveryField()
    {
        var pickupPointId = Guid.NewGuid();
        var older = Listing.Create(new Listing.NewListing(SearchSellerId, "Algebra book", Category.Textbook, Condition.Worn, 25.5m, Now, PickupPointId: pickupPointId)).Value;
        older.Publish(Now.AddDays(30));
        var newer = ActiveListing("Calculator", Now.AddHours(1), 90m);
        var repository = new FakeListingRepository { SearchResult = ([older, newer], 7) };
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(new GetListingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(older.Id, newer.Id);
        result.Value.Items[0].Should().Be(new GetListingsItem(
            older.Id, SearchSellerId, "Algebra book", Category.Textbook, Condition.Worn, 25.5m,
            ListingStatus.Active, pickupPointId, null, false));
        result.Value.Count.Should().Be(2);
        result.Value.TotalCount.Should().Be(7);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("algebra")]
    public async Task Given_ActiveListing_When_Handling_Then_NeverLoadsEveryListingOrMember(string? search)
    {
        var repository = RepositoryWith(ActiveListing("Algebra book", Now));
        var members = new FakeMemberRepository();
        var handler = BuildHandler(repository, members: members);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: search), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        repository.GetAllCount.Should().Be(0);
        members.GetAllCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Given_InvalidPage_When_Handling_Then_ReturnsValidationError(int page)
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Page: page);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listings.InvalidPage");
        result.Error.Message.Should().Be("Page must be at least 1.");
        repository.Items.Should().BeEmpty();
        repository.SearchCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task Given_InvalidPageSize_When_Handling_Then_ReturnsValidationError(int pageSize)
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(PageSize: pageSize);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listings.InvalidPageSize");
        result.Error.Message.Should().Be("Page size must be between 1 and 100.");
        repository.Items.Should().BeEmpty();
        repository.SearchCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_MinPriceGreaterThanMaxPrice_When_Handling_Then_ReturnsValidationError()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(MinPrice: 50m, MaxPrice: 20m);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listings.InvalidPriceRange");
        result.Error.Message.Should().Be("Minimum price cannot be greater than maximum price.");
        repository.Items.Should().BeEmpty();
        repository.SearchCount.Should().Be(0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public async Task Given_PageSizeAtLimit_When_Handling_Then_Succeeds(int pageSize)
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(PageSize: pageSize);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageSize.Should().Be(pageSize);
        repository.LastSearchPageSize.Should().Be(pageSize);
    }

    [Fact]
    public async Task Given_MinPriceEqualToMaxPrice_When_Handling_Then_Succeeds()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(MinPrice: 25m, MaxPrice: 25m);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter.Should().BeEquivalentTo(NoFilter() with { MinPrice = 25m, MaxPrice = 25m });
    }

    [Fact]
    public async Task Given_OnlyMinPriceSet_When_Handling_Then_Succeeds()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(MinPrice: 10m);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter.Should().BeEquivalentTo(NoFilter() with { MinPrice = 10m });
    }

    [Fact]
    public async Task Given_OnlyMaxPriceSet_When_Handling_Then_Succeeds()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(MaxPrice: 100m);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter.Should().BeEquivalentTo(NoFilter() with { MaxPrice = 100m });
    }

    [Fact]
    public async Task Given_CategoryFilter_When_Handling_Then_PassesOnlyTheCategory()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Category: Category.Textbook);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter.Should().BeEquivalentTo(NoFilter() with { Category = Category.Textbook });
    }

    [Fact]
    public async Task Given_SearchPartialAndDifferentCase_When_Handling_Then_Matches()
    {
        var listing = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "OOP textbook", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var other = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 15m, Now.AddHours(1))).Value;
        other.Publish(Now.AddDays(30));
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        repository.Items[other.Id] = other;
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Search: "oop");

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(1);
        result.Value.Items.Single().Id.Should().Be(listing.Id);
        result.Value.TotalCount.Should().Be(1);
        repository.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_SearchWithSurroundingSpaces_When_Handling_Then_StillMatches()
    {
        var listing = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "OOP textbook", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Search: "  oop  ");

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(1);
        result.Value.Items.Single().Id.Should().Be(listing.Id);
        repository.Items.Should().HaveCount(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_SearchEmptyOrWhitespace_When_Handling_Then_DoesNotFilter(string search)
    {
        var first = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        first.Publish(Now.AddDays(30));
        var second = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Lab coat", Category.LabEquipment, Condition.New, 60m, Now.AddHours(1))).Value;
        second.Publish(Now.AddDays(30));
        var repository = new FakeListingRepository();
        repository.Items[first.Id] = first;
        repository.Items[second.Id] = second;
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Search: search);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(2);
        result.Value.TotalCount.Should().Be(2);
        repository.SearchCount.Should().Be(1);
        repository.CandidatesCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SearchMatchesNothing_When_Handling_Then_ReturnsEmpty()
    {
        var listing = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Search: "zzz");

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.Count.Should().Be(0);
        result.Value.TotalCount.Should().Be(0);
        repository.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task Given_CategoryAndSearchTogether_When_Handling_Then_FiltersTheCandidatesAndMatchesTheTitle()
    {
        var match = ActiveListing("OOP textbook", Now, category: Category.Textbook);
        var noMatch = ActiveListing("Algebra book", Now.AddHours(1), category: Category.Textbook);
        var repository = RepositoryWith(match, noMatch);
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Category: Category.Textbook, Search: "oop");

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(match.Id);
        result.Value.TotalCount.Should().Be(1);
        repository.LastCandidatesFilter.Should().BeEquivalentTo(NoFilter() with { Category = Category.Textbook });
        repository.SearchCount.Should().Be(0);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public async Task Given_PageAndPageSize_When_Handling_Then_PassesBothAndReturnsThem(int page, int pageSize)
    {
        var repository = new FakeListingRepository { SearchResult = ([ActiveListing("Scaun birou", Now)], 3) };
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Page: page, PageSize: pageSize);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchPage.Should().Be(page);
        repository.LastSearchPageSize.Should().Be(pageSize);
        result.Value.Page.Should().Be(page);
        result.Value.PageSize.Should().Be(pageSize);
        result.Value.Count.Should().Be(1);
        result.Value.TotalCount.Should().Be(3);
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(null, 5)]
    [InlineData(null, int.MaxValue)]
    [InlineData("laptop", 3)]
    [InlineData("laptop", 5)]
    [InlineData("laptop", int.MaxValue)]
    public async Task Given_ThreeListings_When_PageBeyondEnd_Then_ReturnsEmptyItemsButKeepsTotalCount(string? search, int page)
    {
        var repository = RepositoryWith(
            ActiveListing("Laptop Dell", Now), ActiveListing("Laptop HP", Now), ActiveListing("Laptop Asus", Now));
        var members = new FakeMemberRepository();
        var handler = BuildHandler(repository, members: members);
        var query = new GetListingsQuery(Search: search, Page: page, PageSize: 2);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.Count.Should().Be(0);
        result.Value.TotalCount.Should().Be(3);
        result.Value.Page.Should().Be(page);
        repository.GetAllCount.Should().Be(0);
        members.GetAllCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_DefaultQuery_When_Handling_Then_UsesDefaultPageAndPageSize()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery();

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Page.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
        repository.LastSearchPage.Should().Be(1);
        repository.LastSearchPageSize.Should().Be(20);
        repository.LastSearchNow.Should().Be(Now);
    }

    [Fact]
    public async Task Given_ConditionFilter_When_Handling_Then_PassesOnlyTheCondition()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Condition: Condition.Good);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter.Should().BeEquivalentTo(NoFilter() with { Condition = Condition.Good });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("laptop")]
    public async Task Given_EveryFilterTogether_When_Handling_Then_PassesAllOfThem(string? search)
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(
            Category: Category.Electronics, MinPrice: 10m, MaxPrice: 50m, Search: search, Condition: Condition.Good,
            PickupPointId: PickupPointId, VerifiedSellerOnly: true);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        (repository.LastSearchFilter ?? repository.LastCandidatesFilter).Should().BeEquivalentTo(new ListingSearchFilter(
            new HashSet<Guid>(), Category.Electronics, Condition.Good, 10m, 50m, PickupPointId, VerifiedSellerOnly: true));
    }

    [Fact]
    public async Task Given_PickupPointFilter_When_Handling_Then_PassesOnlyThePickupPoint()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(PickupPointId: PickupPointId);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter.Should().BeEquivalentTo(NoFilter() with { PickupPointId = PickupPointId });
    }

    [Fact]
    public async Task Given_NoFilter_When_Handling_Then_PassesAnEmptyFilter()
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(new GetListingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter.Should().BeEquivalentTo(NoFilter());
    }

    [Theory]
    [InlineData("price_asc", ListingSort.PriceAsc)]
    [InlineData("price_desc", ListingSort.PriceDesc)]
    [InlineData("newest", ListingSort.Newest)]
    [InlineData("relevance", ListingSort.Newest)]
    [InlineData(null, ListingSort.Newest)]
    public async Task Given_Sort_When_HandlingWithoutSearch_Then_PassesTheMatchingListingSort(string? sort, ListingSort expected)
    {
        var repository = new FakeListingRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(new GetListingsQuery(Sort: sort), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchSort.Should().Be(expected);
    }

    [Theory]
    [InlineData("price_asc")]
    [InlineData("price_desc")]
    [InlineData("newest")]
    public async Task Given_MeaningMatchesWithSamePriceAndDate_When_SortingTheSearch_Then_OrdersByIdAscending(string sort)
    {
        var byId = new[] { ActiveListing("Scaun A", Now), ActiveListing("Scaun B", Now), ActiveListing("Scaun C", Now) }
            .OrderBy(l => l.Id).ToArray();
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.AddRange([new(byId[2].Id, 0.9), new(byId[1].Id, 0.8), new(byId[0].Id, 0.7)]);
        var handler = BuildHandler(RepositoryWith(byId), semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "laptop", Sort: sort), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(byId[0].Id, byId[1].Id, byId[2].Id);
    }

    [Fact]
    public async Task Given_UnknownSort_When_Handling_Then_ReturnsValidationErrorAndLeavesRepositoryUnchanged()
    {
        var listing = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Book A", Category.Textbook, Condition.Good, 20m, Now)).Value;
        var repository = RepositoryWith(listing);
        var handler = BuildHandler(repository);
        var query = new GetListingsQuery(Sort: "abc");

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listings.InvalidSort");
        result.Error.Message.Should().Be("Sort must be relevance, newest, price_asc or price_desc.");
        repository.Items.Should().HaveCount(1);
        repository.SearchCount.Should().Be(0);
    }

    private static readonly Guid SearchSellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid PickupPointId = new("22222222-2222-2222-2222-222222222222");

    private static Listing ActiveListing(
        string title, DateTimeOffset createdAt, decimal price = 50m,
        Category category = Category.Electronics, Condition condition = Condition.Good)
    {
        var listing = Listing.Create(new Listing.NewListing(SearchSellerId, title, category, condition, price, createdAt)).Value;
        listing.Publish(createdAt.AddDays(30));
        return listing;
    }

    private static FakeListingRepository RepositoryWith(params Listing[] listings)
    {
        var repository = new FakeListingRepository();
        foreach (var listing in listings)
            repository.Items[listing.Id] = listing;

        return repository;
    }

    [Fact]
    public async Task Given_SearchOfTwoCharacters_When_Handling_Then_DoesNotAskTheSemanticSearchButFindsByTitle()
    {
        var pc = ActiveListing("PC gaming", Now);
        var chair = ActiveListing("Scaun birou", Now);
        var repository = RepositoryWith(pc, chair);
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.Add(new SemanticMatch(chair.Id, 0.9));
        var handler = BuildHandler(repository, semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "pc"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(pc.Id);
        result.Value.Items[0].Match.Should().Be(SearchMatch.Text);
        semanticSearch.Queries.Should().BeEmpty();
        repository.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_SearchOfThreeCharactersWithSpaces_When_Handling_Then_AsksTheSemanticSearchOnceWithTheTrimmedSearch()
    {
        var repository = RepositoryWith(ActiveListing("Laptop Dell", Now));
        var semanticSearch = new FakeSemanticSearch();
        var handler = BuildHandler(repository, semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "  pc1  "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        semanticSearch.Queries.Should().Equal("pc1");
        repository.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task Given_ListingFoundByMeaning_When_Handling_Then_ComesAfterTheTitleMatchesWithMatchMeaning()
    {
        var laptop = ActiveListing("Laptop Dell", Now);
        var calculator = ActiveListing("Calculator portabil", Now.AddHours(5));
        var repository = RepositoryWith(calculator, laptop);
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.Add(new SemanticMatch(calculator.Id, 0.8));
        var handler = BuildHandler(repository, semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "laptop"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(laptop.Id, calculator.Id);
        result.Value.Items.Select(i => i.Match).Should().Equal(SearchMatch.Text, SearchMatch.Meaning);
        repository.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_MeaningMatchThatIsNotACandidate_When_Handling_Then_ReturnsOnlyTheCandidate()
    {
        var candidate = ActiveListing("Calculator portabil", Now);
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.AddRange([new(Guid.NewGuid(), 0.9), new(candidate.Id, 0.7)]);
        var handler = BuildHandler(RepositoryWith(candidate), semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "laptop"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(candidate.Id);
        result.Value.TotalCount.Should().Be(1);
    }

    [Theory]
    [InlineData("relevance")]
    [InlineData(null)]
    public async Task Given_RelevanceOrNoSort_When_Searching_Then_KeepsTextMatchesNewestFirstThenMeaningInGivenOrder(string? sort)
    {
        var olderText = ActiveListing("Laptop Dell", Now);
        var newerText = ActiveListing("Laptop HP", Now.AddHours(1));
        var firstMeaning = ActiveListing("Calculator portabil", Now.AddHours(2));
        var secondMeaning = ActiveListing("Notebook Asus", Now.AddHours(3));
        var repository = RepositoryWith(olderText, secondMeaning, newerText, firstMeaning);
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.AddRange([new(firstMeaning.Id, 0.8), new(secondMeaning.Id, 0.7)]);
        var handler = BuildHandler(repository, semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "laptop", Sort: sort), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(newerText.Id, olderText.Id, firstMeaning.Id, secondMeaning.Id);
        repository.Items.Should().HaveCount(4);
    }

    [Fact]
    public async Task Given_SortNewest_When_Searching_Then_OrdersTextAndMeaningMatchesTogetherByCreatedAt()
    {
        var olderText = ActiveListing("Laptop Dell", Now);
        var newestMeaning = ActiveListing("Calculator portabil", Now.AddHours(2));
        var newerText = ActiveListing("Laptop HP", Now.AddHours(1));
        var repository = RepositoryWith(olderText, newestMeaning, newerText);
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.Add(new SemanticMatch(newestMeaning.Id, 0.8));
        var handler = BuildHandler(repository, semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "laptop", Sort: "newest"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(newestMeaning.Id, newerText.Id, olderText.Id);
        result.Value.Items.Select(i => i.Match).Should().Equal(SearchMatch.Meaning, SearchMatch.Text, SearchMatch.Text);
        repository.Items.Should().HaveCount(3);
    }

    [Fact]
    public async Task Given_SortPriceAscending_When_Searching_Then_OrdersTextAndMeaningMatchesTogetherByPrice()
    {
        var text = ActiveListing("Laptop Dell", Now, 40m);
        var cheapMeaning = ActiveListing("Calculator portabil", Now, 10m);
        var expensiveMeaning = ActiveListing("Notebook Asus", Now, 70m);
        var repository = RepositoryWith(text, cheapMeaning, expensiveMeaning);
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.AddRange([new(expensiveMeaning.Id, 0.8), new(cheapMeaning.Id, 0.7)]);
        var handler = BuildHandler(repository, semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "laptop", Sort: "price_asc"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(cheapMeaning.Id, text.Id, expensiveMeaning.Id);
        repository.Items.Should().HaveCount(3);
    }

    [Fact]
    public async Task Given_SortPriceDescending_When_Searching_Then_OrdersTextAndMeaningMatchesTogetherByPrice()
    {
        var text = ActiveListing("Laptop Dell", Now, 40m);
        var cheapMeaning = ActiveListing("Calculator portabil", Now, 10m);
        var expensiveMeaning = ActiveListing("Notebook Asus", Now, 70m);
        var repository = RepositoryWith(text, cheapMeaning, expensiveMeaning);
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.AddRange([new(cheapMeaning.Id, 0.8), new(expensiveMeaning.Id, 0.7)]);
        var handler = BuildHandler(repository, semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "laptop", Sort: "price_desc"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(expensiveMeaning.Id, text.Id, cheapMeaning.Id);
        repository.Items.Should().HaveCount(3);
    }

    [Fact]
    public async Task Given_TextAndMeaningMatches_When_RequestingSecondPage_Then_TotalCountCountsBothAndPagingComesAfterTheOrder()
    {
        var olderText = ActiveListing("Laptop Dell", Now);
        var newerText = ActiveListing("Laptop HP", Now.AddHours(1));
        var firstMeaning = ActiveListing("Calculator portabil", Now);
        var secondMeaning = ActiveListing("Notebook Asus", Now);
        var repository = RepositoryWith(olderText, newerText, firstMeaning, secondMeaning);
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.AddRange([new(firstMeaning.Id, 0.8), new(secondMeaning.Id, 0.7)]);
        var handler = BuildHandler(repository, semanticSearch);

        var result = await handler.HandleAsync(
            new GetListingsQuery(Search: "laptop", Page: 2, PageSize: 2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(firstMeaning.Id, secondMeaning.Id);
        result.Value.Count.Should().Be(2);
        result.Value.TotalCount.Should().Be(4);
        repository.Items.Should().HaveCount(4);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_NoSearch_When_Handling_Then_DoesNotAskTheSemanticSearchAndEveryMatchIsNull(string? search)
    {
        var older = ActiveListing("Laptop Dell", Now);
        var newer = ActiveListing("Scaun birou", Now.AddHours(1));
        var repository = RepositoryWith(older, newer);
        var semanticSearch = new FakeSemanticSearch();
        semanticSearch.Matches.Add(new SemanticMatch(older.Id, 0.9));
        var handler = BuildHandler(repository, semanticSearch);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: search), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(newer.Id, older.Id);
        result.Value.Items.Should().OnlyContain(i => i.Match == null);
        semanticSearch.Queries.Should().BeEmpty();
        repository.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_PromotedListing_When_HandlingWithoutSearch_Then_OnlyThatItemHasTheFlag()
    {
        var promoted = ActiveListing("Scaun birou", Now);
        var other = ActiveListing("Masa birou", Now.AddHours(1));
        promoted.Promote(Now.AddDays(7));
        var handler = BuildHandler(new FakeListingRepository { SearchResult = ([promoted, other], 2) });

        var result = await handler.HandleAsync(new GetListingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.IsPromoted).Should().Equal(true, false);
    }

    [Fact]
    public async Task Given_ExpiredPromotion_When_HandlingWithoutSearch_Then_PassesTheClockAndTheItemHasNoFlag()
    {
        var once = ActiveListing("Scaun birou", Now);
        once.Promote(Now.AddDays(1));
        var repository = new FakeListingRepository { SearchResult = ([once], 1) };
        var handler = BuildHandler(repository, timeProvider: new FixedTimeProvider(Now.AddDays(2)));

        var result = await handler.HandleAsync(new GetListingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchNow.Should().Be(Now.AddDays(2));
        result.Value.Items.Single().IsPromoted.Should().BeFalse();
    }

    [Theory]
    [InlineData("price_asc")]
    [InlineData("price_desc")]
    [InlineData("newest")]
    [InlineData("relevance")]
    public async Task Given_PromotedListing_When_SearchingWithAnySort_Then_PromotedComesFirst(string sort)
    {
        var cheapOldest = ActiveListing("Laptop Dell", Now, price: 10m);
        var promoted = ActiveListing("Laptop HP", Now.AddHours(1), price: 50m);
        var expensiveNewest = ActiveListing("Laptop Asus", Now.AddHours(2), price: 100m);
        promoted.Promote(Now.AddDays(7));
        var handler = BuildHandler(RepositoryWith(cheapOldest, promoted, expensiveNewest));

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "laptop", Sort: sort), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(3);
        result.Value.Items[0].Id.Should().Be(promoted.Id);
        result.Value.Items.Select(i => i.IsPromoted).Should().Equal(true, false, false);
    }

    [Fact]
    public async Task Given_PromotedListing_When_HandlingWithSearch_Then_StaysPromotedInSort()
    {
        var promotedOlder = ActiveListing("Laptop Dell", Now, price: 100m);
        var newerNotPromoted = ActiveListing("Laptop HP", Now.AddHours(1), price: 50m);
        promotedOlder.Promote(Now.AddDays(7));
        var repository = RepositoryWith(promotedOlder, newerNotPromoted);
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(new GetListingsQuery(Search: "laptop", Sort: "price_asc"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(promotedOlder.Id, newerNotPromoted.Id);
    }
}
