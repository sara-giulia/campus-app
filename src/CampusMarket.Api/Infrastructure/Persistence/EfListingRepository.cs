using CampusMarket.Api.Domain.Listings;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfListingRepository(CampusMarketDbContext db) : IListingRepository
{
    public async Task<bool> AddAsync(Listing listing, CancellationToken ct = default)
    {
        if (await db.Listings.AnyAsync(l => l.Id == listing.Id, ct))
            return false;

        db.Listings.Add(listing);
        return true;
    }

    public Task<Listing?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Listings
            .Include(l => l.Reservations)
            .FirstOrDefaultAsync(l => l.Id == id, ct);

    // Tracked on purpose: the reservation expiry job changes the listings it reads here,
    // and EF Core needs the original Version for the concurrency check when it saves.
    public async Task<IReadOnlyList<Listing>> GetAllAsync(CancellationToken ct = default) =>
        await db.Listings
            .Include(l => l.Reservations)
            .ToListAsync(ct);

    public void Update(Listing listing) => db.Listings.Update(listing);

    public void Delete(Listing listing) => db.Listings.Remove(listing);

    // Targeted reads (load by ids / by seller / count instead of GetAllAsync).
    // Tracked and with the reservations, like GetAllAsync.

    public async Task<IReadOnlyList<Listing>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        var wanted = ids.ToArray();
        return await db.Listings
            .Include(l => l.Reservations)
            .Where(l => wanted.Contains(l.Id))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Listing>> GetActiveBySellerAsync(Guid sellerId, CancellationToken ct = default) =>
        await db.Listings
            .Include(l => l.Reservations)
            .Where(l => l.SellerId == sellerId && l.Status == ListingStatus.Active)
            .OrderByDescending(l => l.CreatedAt)
            .ThenBy(l => l.Id)
            .ToListAsync(ct);

    public Task<int> CountActiveReservationsAsync(Guid memberId, CancellationToken ct = default) =>
        db.Set<Reservation>()
            .CountAsync(r => r.MemberId == memberId && r.Status == ReservationStatus.Active, ct);
}
