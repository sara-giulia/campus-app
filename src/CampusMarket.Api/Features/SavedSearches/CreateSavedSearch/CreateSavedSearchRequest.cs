using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.SavedSearches.CreateSavedSearch;

// The same criteria as the filters of GET /listings: search (here keyword), category, condition, minPrice, maxPrice.
public sealed record CreateSavedSearchRequest(
    string? Keyword,
    Category? Category,
    Condition? Condition,
    decimal? MinPrice,
    decimal? MaxPrice);
