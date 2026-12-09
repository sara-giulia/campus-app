using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.SavedSearches;

namespace CampusMarket.Api.Features.SavedSearches.GetMySavedSearches;

// The member's saved searches, newest first.
public sealed class GetMySavedSearchesHandler(ISavedSearchRepository savedSearches)
    : IQueryHandler<GetMySavedSearchesQuery, GetMySavedSearchesResponse>
{
    public async Task<Result<GetMySavedSearchesResponse>> HandleAsync(
        GetMySavedSearchesQuery query, CancellationToken ct)
    {
        var searches = await savedSearches.GetByMemberAsync(query.MemberId, ct);
        var items = searches.Select(SavedSearchResponse.From).ToList();

        return new GetMySavedSearchesResponse(items, items.Count);
    }
}
