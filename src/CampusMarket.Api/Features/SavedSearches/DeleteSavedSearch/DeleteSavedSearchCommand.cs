using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.SavedSearches.DeleteSavedSearch;

// The member comes from the token, the search from the route.
public sealed record DeleteSavedSearchCommand(Guid MemberId, Guid SavedSearchId) : ICommand<Guid>;
