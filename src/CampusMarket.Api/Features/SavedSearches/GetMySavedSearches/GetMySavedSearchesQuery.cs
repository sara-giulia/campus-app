using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.SavedSearches.GetMySavedSearches;

// The member comes from the token. No paging: a member keeps at most SavedSearch.MaxPerMember searches.
public sealed record GetMySavedSearchesQuery(Guid MemberId) : IQuery<GetMySavedSearchesResponse>;
