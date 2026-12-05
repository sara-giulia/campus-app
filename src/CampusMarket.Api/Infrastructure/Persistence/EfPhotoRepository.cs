using CampusMarket.Api.Domain.Photos;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfPhotoRepository(CampusMarketDbContext db) : IPhotoRepository
{
    public Task AddAsync(Photo photo, CancellationToken ct = default)
    {
        db.Photos.Add(photo);
        return Task.CompletedTask;
    }

    public Task<Photo?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Photos.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<Photo>> GetByListingAsync(Guid listingId, CancellationToken ct = default) =>
        await db.Photos.AsNoTracking().Where(p => p.ListingId == listingId).ToListAsync(ct);

    // One query for all the listings (at most a few photos each); the first by Position is picked in memory.
    // CreatedAt and Id only break a tie, so the answer never depends on the row order.
    public async Task<IReadOnlyDictionary<Guid, Photo>> GetCoversAsync(
        IReadOnlyCollection<Guid> listingIds, CancellationToken ct = default)
    {
        if (listingIds.Count == 0)
            return new Dictionary<Guid, Photo>();

        var photos = await db.Photos.AsNoTracking()
            .Where(p => listingIds.Contains(p.ListingId))
            .ToListAsync(ct);

        return photos
            .Where(p => !p.IsPlaceholder)
            .GroupBy(p => p.ListingId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(p => p.Position).ThenBy(p => p.CreatedAt).ThenBy(p => p.Id).First());
    }

    public Task<int> CountForListingAsync(Guid listingId, CancellationToken ct = default) =>
        db.Photos.CountAsync(p => p.ListingId == listingId, ct);

    public Task<int> CountModelImagesSinceAsync(DateTimeOffset since, CancellationToken ct = default) =>
        db.Photos.CountAsync(
            p => p.IsGenerated && p.ContentType != PhotoFormat.Svg.ContentType && p.CreatedAt >= since, ct);

    public void Update(Photo photo) => db.Photos.Update(photo);

    public void Delete(Photo photo) => db.Photos.Remove(photo);
}
