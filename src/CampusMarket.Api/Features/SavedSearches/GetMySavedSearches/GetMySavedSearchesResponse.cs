namespace CampusMarket.Api.Features.SavedSearches.GetMySavedSearches;

public sealed record GetMySavedSearchesResponse(IReadOnlyList<SavedSearchResponse> Items, int Count);
