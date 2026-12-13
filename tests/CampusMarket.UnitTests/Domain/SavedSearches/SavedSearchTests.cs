using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.SavedSearches;

namespace CampusMarket.UnitTests.Domain.SavedSearches;

public class SavedSearchTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid MemberId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SellerId = new("22222222-2222-2222-2222-222222222222");

    private static SavedSearch Build(
        string? keyword = "Casio", Category? category = Category.Electronics, Condition? condition = Condition.Good,
        decimal? minPrice = 10m, decimal? maxPrice = 50m) =>
        SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, keyword, category, condition, minPrice, maxPrice, Now)).Value;

    private static Listing PublishedListing(Category category = Category.Electronics, Condition condition = Condition.Good, decimal price = 25m)
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Casio calculator", category, condition, price, Now)).Value;
        listing.Publish(Now.AddDays(30));
        return listing;
    }

    private static Listing DraftWithoutPrice() =>
        Listing.Create(new Listing.NewListing(SellerId, "Casio calculator", Category.Electronics, Condition.Good, null, Now)).Value;

    [Fact]
    public void Given_AllCriteria_When_Creating_Then_KeepsEveryValue()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, "  Casio  ", Category.Electronics, Condition.Good, 10m, 50m, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.MemberId.Should().Be(MemberId);
        result.Value.Keyword.Should().Be("Casio");
        result.Value.Category.Should().Be(Category.Electronics);
        result.Value.Condition.Should().Be(Condition.Good);
        result.Value.MinPrice.Should().Be(10m);
        result.Value.MaxPrice.Should().Be(50m);
        result.Value.CreatedAt.Should().Be(Now);
    }

    [Fact]
    public void Given_TwoSearches_When_Creating_Then_EachGetsItsOwnId()
    {
        var first = Build();
        var second = Build();

        first.Id.Should().NotBe(second.Id);
    }

    [Fact]
    public void Given_EmptyMember_When_Creating_Then_ReturnsMemberEmpty()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(Guid.Empty, "Casio", null, null, null, null, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("SavedSearch.MemberEmpty", "Member id must not be empty.", ErrorType.Validation));
    }

    [Fact]
    public void Given_KeywordOf100CharactersWithSpacesAround_When_Creating_Then_KeepsItTrimmed()
    {
        var keyword = new string('a', SavedSearch.MaxKeywordLength);

        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, $"  {keyword}  ", null, null, null, null, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Keyword.Should().Be(keyword);
    }

    [Fact]
    public void Given_KeywordOf101Characters_When_Creating_Then_ReturnsKeywordTooLong()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, new string('a', SavedSearch.MaxKeywordLength + 1), null, null, null, null, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("SavedSearch.KeywordTooLong", "Keyword must have at most 100 characters.", ErrorType.Validation));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_BlankKeywordAndCategory_When_Creating_Then_StoresNullKeyword(string? keyword)
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, keyword, Category.Notes, null, null, null, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Keyword.Should().BeNull();
    }

    [Fact]
    public void Given_OnlySpacesAsKeyword_When_Creating_Then_ReturnsNoCriteria()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, "   ", null, null, null, null, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "SavedSearch.NoCriteria", "Set at least one criterion: keyword, category, condition or price.", ErrorType.Validation));
    }

    [Fact]
    public void Given_UndefinedCategory_When_Creating_Then_ReturnsInvalidCategory()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, (Category)99, null, null, null, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("SavedSearch.InvalidCategory", "Unknown category.", ErrorType.Validation));
    }

    [Fact]
    public void Given_UndefinedCondition_When_Creating_Then_ReturnsInvalidCondition()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, (Condition)99, null, null, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("SavedSearch.InvalidCondition", "Unknown condition.", ErrorType.Validation));
    }

    [Fact]
    public void Given_NegativeMinPrice_When_Creating_Then_ReturnsInvalidPrice()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, null, -0.01m, null, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("SavedSearch.InvalidPrice", "Prices must not be negative.", ErrorType.Validation));
    }

    [Fact]
    public void Given_NegativeMaxPrice_When_Creating_Then_ReturnsInvalidPrice()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, null, null, -0.01m, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("SavedSearch.InvalidPrice", "Prices must not be negative.", ErrorType.Validation));
    }

    [Fact]
    public void Given_MinPriceZero_When_Creating_Then_Succeeds()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, null, 0m, null, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.MinPrice.Should().Be(0m);
    }

    [Fact]
    public void Given_MaxPriceZero_When_Creating_Then_Succeeds()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, null, null, 0m, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.MaxPrice.Should().Be(0m);
    }

    [Fact]
    public void Given_MinEqualToMax_When_Creating_Then_Succeeds()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, null, 10m, 10m, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.MinPrice.Should().Be(10m);
        result.Value.MaxPrice.Should().Be(10m);
    }

    [Fact]
    public void Given_MinAboveMax_When_Creating_Then_ReturnsInvalidPriceRange()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, null, 10m, 9.99m, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "SavedSearch.InvalidPriceRange", "Minimum price cannot be greater than maximum price.", ErrorType.Validation));
    }

    [Fact]
    public void Given_NoCriteria_When_Creating_Then_ReturnsNoCriteria()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, null, null, null, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("SavedSearch.NoCriteria");
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public void Given_OnlyKeyword_When_Creating_Then_Succeeds()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, "Casio", null, null, null, null, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Keyword.Should().Be("Casio");
    }

    [Fact]
    public void Given_OnlyCategory_When_Creating_Then_Succeeds()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, Category.Textbook, null, null, null, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Category.Should().Be(Category.Textbook);
    }

    [Fact]
    public void Given_OnlyCondition_When_Creating_Then_Succeeds()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, Condition.New, null, null, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Condition.Should().Be(Condition.New);
    }

    [Fact]
    public void Given_OnlyMinPrice_When_Creating_Then_Succeeds()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, null, 5m, null, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.MinPrice.Should().Be(5m);
        result.Value.MaxPrice.Should().BeNull();
    }

    [Fact]
    public void Given_OnlyMaxPrice_When_Creating_Then_Succeeds()
    {
        var result = SavedSearch.Create(new SavedSearch.NewSavedSearch(MemberId, null, null, null, null, 5m, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.MaxPrice.Should().Be(5m);
        result.Value.MinPrice.Should().BeNull();
    }

    [Fact]
    public void Given_KeywordsDifferingOnlyInCase_When_ComparingCriteria_Then_ReturnsTrue()
    {
        var search = Build(keyword: "Casio");

        search.HasSameCriteria(Build(keyword: "CASIO")).Should().BeTrue();
    }

    [Fact]
    public void Given_BothWithoutKeyword_When_ComparingCriteria_Then_ReturnsTrue()
    {
        var search = Build(keyword: null);

        search.HasSameCriteria(Build(keyword: null)).Should().BeTrue();
    }

    [Fact]
    public void Given_DifferentKeyword_When_ComparingCriteria_Then_ReturnsFalse()
    {
        var search = Build(keyword: "Casio");

        search.HasSameCriteria(Build(keyword: "Texas")).Should().BeFalse();
    }

    [Fact]
    public void Given_KeywordOnlyOnOneSide_When_ComparingCriteria_Then_ReturnsFalse()
    {
        var search = Build(keyword: "Casio");

        search.HasSameCriteria(Build(keyword: null)).Should().BeFalse();
    }

    [Fact]
    public void Given_DifferentCategory_When_ComparingCriteria_Then_ReturnsFalse()
    {
        var search = Build();

        search.HasSameCriteria(Build(category: Category.Textbook)).Should().BeFalse();
    }

    [Fact]
    public void Given_DifferentCondition_When_ComparingCriteria_Then_ReturnsFalse()
    {
        var search = Build();

        search.HasSameCriteria(Build(condition: Condition.Worn)).Should().BeFalse();
    }

    [Fact]
    public void Given_DifferentMinPrice_When_ComparingCriteria_Then_ReturnsFalse()
    {
        var search = Build();

        search.HasSameCriteria(Build(minPrice: 11m)).Should().BeFalse();
    }

    [Fact]
    public void Given_DifferentMaxPrice_When_ComparingCriteria_Then_ReturnsFalse()
    {
        var search = Build();

        search.HasSameCriteria(Build(maxPrice: 49m)).Should().BeFalse();
    }

    [Fact]
    public void Given_SearchWithOnlyKeyword_When_MatchingFilters_Then_MatchesEveryListing()
    {
        var search = Build(category: null, condition: null, minPrice: null, maxPrice: null);

        search.MatchesFilters(DraftWithoutPrice()).Should().BeTrue();
    }

    [Fact]
    public void Given_SameCategory_When_MatchingFilters_Then_ReturnsTrue()
    {
        var search = Build(keyword: null, condition: null, minPrice: null, maxPrice: null);

        search.MatchesFilters(PublishedListing(category: Category.Electronics)).Should().BeTrue();
    }

    [Fact]
    public void Given_OtherCategory_When_MatchingFilters_Then_ReturnsFalse()
    {
        var search = Build(keyword: null, condition: null, minPrice: null, maxPrice: null);

        search.MatchesFilters(PublishedListing(category: Category.Notes)).Should().BeFalse();
    }

    [Fact]
    public void Given_SameCondition_When_MatchingFilters_Then_ReturnsTrue()
    {
        var search = Build(keyword: null, category: null, minPrice: null, maxPrice: null);

        search.MatchesFilters(PublishedListing(condition: Condition.Good)).Should().BeTrue();
    }

    [Fact]
    public void Given_OtherCondition_When_MatchingFilters_Then_ReturnsFalse()
    {
        var search = Build(keyword: null, category: null, minPrice: null, maxPrice: null);

        search.MatchesFilters(PublishedListing(condition: Condition.Worn)).Should().BeFalse();
    }

    [Fact]
    public void Given_PriceEqualToMin_When_MatchingFilters_Then_ReturnsTrue()
    {
        var search = Build(keyword: null, category: null, condition: null, minPrice: 25m, maxPrice: null);

        search.MatchesFilters(PublishedListing(price: 25m)).Should().BeTrue();
    }

    [Fact]
    public void Given_PriceBelowMin_When_MatchingFilters_Then_ReturnsFalse()
    {
        var search = Build(keyword: null, category: null, condition: null, minPrice: 25m, maxPrice: null);

        search.MatchesFilters(PublishedListing(price: 24.99m)).Should().BeFalse();
    }

    [Fact]
    public void Given_PriceEqualToMax_When_MatchingFilters_Then_ReturnsTrue()
    {
        var search = Build(keyword: null, category: null, condition: null, minPrice: null, maxPrice: 25m);

        search.MatchesFilters(PublishedListing(price: 25m)).Should().BeTrue();
    }

    [Fact]
    public void Given_PriceAboveMax_When_MatchingFilters_Then_ReturnsFalse()
    {
        var search = Build(keyword: null, category: null, condition: null, minPrice: null, maxPrice: 25m);

        search.MatchesFilters(PublishedListing(price: 25.01m)).Should().BeFalse();
    }

    [Fact]
    public void Given_DraftWithoutPriceAndMinPrice_When_MatchingFilters_Then_ReturnsFalse()
    {
        var search = Build(keyword: null, category: null, condition: null, minPrice: 0m, maxPrice: null);

        search.MatchesFilters(DraftWithoutPrice()).Should().BeFalse();
    }

    [Fact]
    public void Given_DraftWithoutPriceAndMaxPrice_When_MatchingFilters_Then_ReturnsFalse()
    {
        var search = Build(keyword: null, category: null, condition: null, minPrice: null, maxPrice: 1000m);

        search.MatchesFilters(DraftWithoutPrice()).Should().BeFalse();
    }
}
