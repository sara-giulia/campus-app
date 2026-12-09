using CampusMarket.Api.Domain.SavedSearches;

namespace CampusMarket.UnitTests.Fakes;

// In memory, like EfSavedSearchRepository.
public sealed class FakeSavedSearchRepository : ISavedSearchRepository
{
    public List<SavedSearch> Searches { get; } = new();

    public List<SavedSearchMatch> Matches { get; } = new();

    public int GetAllCount { get; private set; }

    public void Add(SavedSearch search) => Searches.Add(search);

    public Task<SavedSearch?> GetForMemberAsync(Guid memberId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(Searches.FirstOrDefault(s => s.Id == id && s.MemberId == memberId));

    public Task<IReadOnlyList<SavedSearch>> GetByMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        IReadOnlyList<SavedSearch> searches = Searches
            .Where(s => s.MemberId == memberId)
            .OrderByDescending(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .ToList();
        return Task.FromResult(searches);
    }

    public Task<IReadOnlyList<SavedSearch>> GetAllAsync(CancellationToken ct = default)
    {
        GetAllCount++;
        IReadOnlyList<SavedSearch> searches = Searches.ToList();
        return Task.FromResult(searches);
    }

    public void Delete(SavedSearch search)
    {
        Searches.Remove(search);
        Matches.RemoveAll(m => m.SavedSearchId == search.Id);
    }

    public void AddMatch(SavedSearchMatch match) => Matches.Add(match);

    public Task<IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>> GetMatchedListingIdsAsync(
        IReadOnlyCollection<Guid> savedSearchIds, CancellationToken ct = default)
    {
        IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> matched = Matches
            .Where(m => savedSearchIds.Contains(m.SavedSearchId))
            .GroupBy(m => m.SavedSearchId)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<Guid>)g.Select(m => m.ListingId).ToHashSet());
        return Task.FromResult(matched);
    }
}
