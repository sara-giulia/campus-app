using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.SavedSearches.CreateSavedSearch;

// The member comes from the token, the criteria from the body.
public sealed record CreateSavedSearchCommand(
    Guid MemberId,
    string? Keyword,
    Category? Category,
    Condition? Condition,
    decimal? MinPrice,
    decimal? MaxPrice) : ICommand<SavedSearchResponse>;
