using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.SavedSearches;

namespace CampusMarket.Api.Features.SavedSearches;

// One saved search, as POST returns it and GET lists it.
public sealed record SavedSearchResponse(
    Guid Id,
    string? Keyword,
    Category? Category,
    Condition? Condition,
    decimal? MinPrice,
    decimal? MaxPrice,
    DateTimeOffset CreatedAt)
{
    public static SavedSearchResponse From(SavedSearch search) => new(
        search.Id,
        search.Keyword,
        search.Category,
        search.Condition,
        search.MinPrice,
        search.MaxPrice,
        search.CreatedAt);
}
