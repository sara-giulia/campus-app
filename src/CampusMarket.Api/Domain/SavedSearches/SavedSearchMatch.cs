namespace CampusMarket.Api.Domain.SavedSearches;

// A listing a saved search already matched, so it is announced at most once. The listings that match
// when the search is saved are recorded too (without a notification): the member saw them in the
// search, only the ones that appear later are news. One row per search and listing (unique index).
public sealed class SavedSearchMatch
{
    public Guid Id { get; private set; }
    public Guid SavedSearchId { get; private set; }
    public Guid ListingId { get; private set; }
    public DateTimeOffset MatchedAt { get; private set; }

    private SavedSearchMatch() { }

    public static SavedSearchMatch Create(Guid savedSearchId, Guid listingId, DateTimeOffset matchedAt) => new()
    {
        Id = Guid.NewGuid(),
        SavedSearchId = savedSearchId,
        ListingId = listingId,
        MatchedAt = matchedAt
    };
}
