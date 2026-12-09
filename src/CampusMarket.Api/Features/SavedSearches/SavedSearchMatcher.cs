using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.SavedSearches;

namespace CampusMarket.Api.Features.SavedSearches;

// Which listings a saved search finds. Used when a search is saved (the listings found then are recorded
// without a notification) and by the background job (the ones found later are announced).
public static class SavedSearchMatcher
{
    // The listings the member would see in the search (GET /listings): Active and complete, not from a
    // suspended seller and not from a member they blocked. Their own listings are left out too.
    public static IReadOnlyList<Listing> Candidates(
        IEnumerable<Listing> listings, Guid memberId, IReadOnlySet<Guid> suspendedIds, IReadOnlySet<Guid> blockedIds) =>
        listings
            .Where(l => l.Status == ListingStatus.Active && l.IsComplete
                        && l.SellerId != memberId
                        && !suspendedIds.Contains(l.SellerId)
                        && !blockedIds.Contains(l.SellerId))
            .ToList();

    // The keyword is matched in the title like the text search of GET /listings (SearchText.Fold:
    // case and diacritics ignored). The search by meaning is not used here.
    public static IEnumerable<Listing> Find(SavedSearch search, IEnumerable<Listing> candidates)
    {
        var keyword = search.Keyword is null ? null : SearchText.Fold(search.Keyword);

        return candidates.Where(l =>
            search.MatchesFilters(l)
            && (keyword is null || SearchText.Fold(l.Title).Contains(keyword, StringComparison.Ordinal)));
    }
}
