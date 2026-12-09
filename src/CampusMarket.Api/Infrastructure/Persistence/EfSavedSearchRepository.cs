using CampusMarket.Api.Domain.SavedSearches;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfSavedSearchRepository(CampusMarketDbContext db) : ISavedSearchRepository
{
    public void Add(SavedSearch search) => db.SavedSearches.Add(search);

    public Task<SavedSearch?> GetForMemberAsync(Guid memberId, Guid id, CancellationToken ct = default) =>
        db.SavedSearches.FirstOrDefaultAsync(s => s.Id == id && s.MemberId == memberId, ct);

    public async Task<IReadOnlyList<SavedSearch>> GetByMemberAsync(Guid memberId, CancellationToken ct = default) =>
        await db.SavedSearches
            .AsNoTracking()
            .Where(s => s.MemberId == memberId)
            .OrderByDescending(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SavedSearch>> GetAllAsync(CancellationToken ct = default) =>
        await db.SavedSearches.AsNoTracking().ToListAsync(ct);

    public void Delete(SavedSearch search) => db.SavedSearches.Remove(search);

    public void AddMatch(SavedSearchMatch match) => db.SavedSearchMatches.Add(match);

    public async Task<IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>> GetMatchedListingIdsAsync(
        IReadOnlyCollection<Guid> savedSearchIds, CancellationToken ct = default)
    {
        // An array, so Npgsql sends one "= ANY(@ids)" parameter.
        var ids = savedSearchIds.ToArray();
        var pairs = await db.SavedSearchMatches
            .AsNoTracking()
            .Where(m => ids.Contains(m.SavedSearchId))
            .Select(m => new { m.SavedSearchId, m.ListingId })
            .ToListAsync(ct);

        return pairs
            .GroupBy(p => p.SavedSearchId)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<Guid>)g.Select(p => p.ListingId).ToHashSet());
    }
}
