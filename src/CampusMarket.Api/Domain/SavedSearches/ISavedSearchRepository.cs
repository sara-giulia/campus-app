namespace CampusMarket.Api.Domain.SavedSearches;

public interface ISavedSearchRepository
{
    /// <summary>
    /// Adds a saved search to the current unit of work. Saved by the next CommitAsync.
    /// </summary>
    void Add(SavedSearch search);

    /// <summary>
    /// Returns the member's saved search, or null if it does not exist or belongs to someone else
    /// (the endpoint answers 404 in both cases). The returned search is tracked, so Delete works on it.
    /// </summary>
    Task<SavedSearch?> GetForMemberAsync(Guid memberId, Guid id, CancellationToken ct = default);

    /// <summary>
    /// Returns the member's saved searches, newest first. Read-only snapshot: not tracked.
    /// </summary>
    Task<IReadOnlyList<SavedSearch>> GetByMemberAsync(Guid memberId, CancellationToken ct = default);

    /// <summary>
    /// Returns every saved search, of every member. Read-only snapshot: not tracked.
    /// </summary>
    Task<IReadOnlyList<SavedSearch>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Removes a saved search; its matches go with it (cascade in the database).
    /// </summary>
    void Delete(SavedSearch search);

    /// <summary>
    /// Adds a match to the current unit of work. Saved by the next CommitAsync.
    /// </summary>
    void AddMatch(SavedSearchMatch match);

    /// <summary>
    /// The listings each of these searches already matched, by search id. A search without matches
    /// is not in the dictionary.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>> GetMatchedListingIdsAsync(
        IReadOnlyCollection<Guid> savedSearchIds, CancellationToken ct = default);
}
