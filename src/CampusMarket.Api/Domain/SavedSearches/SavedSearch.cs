using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Domain.SavedSearches;

// A search a member saved to be told when a new listing matches it. Every criterion is optional, but
// at least one must be set (a search without criteria would match every new listing).
// The keyword is matched against the title the same way as the search of GET /listings (case and
// diacritics ignored); the prices are inclusive, like the minPrice/maxPrice filters.
public sealed class SavedSearch
{
    public const int MaxKeywordLength = 100;
    // How many searches one member can keep: the background job checks each one on every run.
    public const int MaxPerMember = 20;

    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    public string? Keyword { get; private set; }
    public Category? Category { get; private set; }
    public Condition? Condition { get; private set; }
    public decimal? MinPrice { get; private set; }
    public decimal? MaxPrice { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private SavedSearch() { }

    // The criteria a member picks when saving a search. At least one of the four optional criteria
    // (keyword, category, condition, min/max price) must be set; Create refuses an all-null input.
    public sealed record NewSavedSearch(
        Guid MemberId,
        string? Keyword,
        Category? Category,
        Condition? Condition,
        decimal? MinPrice,
        decimal? MaxPrice,
        DateTimeOffset CreatedAt);

    public static Result<SavedSearch> Create(NewSavedSearch input)
    {
        var (memberId, keyword, category, condition, minPrice, maxPrice, createdAt) = input;
        if (memberId == Guid.Empty)
            return Result<SavedSearch>.Failure(
                Error.Validation("SavedSearch.MemberEmpty", "Member id must not be empty."));

        var trimmed = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();

        if (trimmed is { Length: > MaxKeywordLength })
            return Result<SavedSearch>.Failure(
                Error.Validation("SavedSearch.KeywordTooLong", $"Keyword must have at most {MaxKeywordLength} characters."));

        if (category is { } c && !Enum.IsDefined(c))
            return Result<SavedSearch>.Failure(
                Error.Validation("SavedSearch.InvalidCategory", "Unknown category."));

        if (condition is { } k && !Enum.IsDefined(k))
            return Result<SavedSearch>.Failure(
                Error.Validation("SavedSearch.InvalidCondition", "Unknown condition."));

        if (minPrice < 0 || maxPrice < 0)
            return Result<SavedSearch>.Failure(
                Error.Validation("SavedSearch.InvalidPrice", "Prices must not be negative."));

        if (minPrice > maxPrice)
            return Result<SavedSearch>.Failure(
                Error.Validation("SavedSearch.InvalidPriceRange", "Minimum price cannot be greater than maximum price."));

        if (trimmed is null && category is null && condition is null && minPrice is null && maxPrice is null)
            return Result<SavedSearch>.Failure(
                Error.Validation("SavedSearch.NoCriteria", "Set at least one criterion: keyword, category, condition or price."));

        return new SavedSearch
        {
            Id = Guid.NewGuid(),
            MemberId = memberId,
            Keyword = trimmed,
            Category = category,
            Condition = condition,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            CreatedAt = createdAt
        };
    }

    // Same criteria as another search; the keyword is compared ignoring case only (the stored text is
    // kept as the member typed it). Used to refuse saving the same search twice.
    public bool HasSameCriteria(SavedSearch other) =>
        string.Equals(Keyword, other.Keyword, StringComparison.OrdinalIgnoreCase)
        && Category == other.Category
        && Condition == other.Condition
        && MinPrice == other.MinPrice
        && MaxPrice == other.MaxPrice;

    // The criteria other than the keyword; the keyword needs the folded text of the search
    // (Common/Search), so the caller checks it.
    public bool MatchesFilters(Listing listing) =>
        (Category is null || listing.Category == Category)
        && (Condition is null || listing.Condition == Condition)
        && (MinPrice is null || listing.Price?.Amount >= MinPrice)
        && (MaxPrice is null || listing.Price?.Amount <= MaxPrice);
}
