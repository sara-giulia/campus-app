using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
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

    public async Task<(IReadOnlyList<Listing> Items, int TotalCount)> SearchAsync(
        ListingSearchFilter filter, ListingSort sort, DateTimeOffset now, int page, int pageSize,
        CancellationToken ct = default)
    {
        var query = Matching(filter);
        var total = await query.CountAsync(ct);

        // long: for a very large page the int product overflows to a negative offset, which PostgreSQL rejects.
        var offset = (long)(page - 1) * pageSize;
        if (offset >= total)
            return ([], total);

        // Listing.IsPromotedAt in SQL. The null check stays: without it a listing that was never promoted
        // compares as NULL, and PostgreSQL puts NULL first in a descending order.
        var promotedFirst = query.OrderByDescending(l => l.PromotedUntil != null && l.PromotedUntil > now);
        var sorted = sort switch
        {
            ListingSort.PriceAsc => promotedFirst.ThenBy(l => (decimal)(object)l.Price!),
            ListingSort.PriceDesc => promotedFirst.ThenByDescending(l => (decimal)(object)l.Price!),
            _ => promotedFirst.ThenByDescending(l => l.CreatedAt)
        };

        var items = await sorted
            .ThenBy(l => l.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyList<Listing>> GetSearchCandidatesAsync(
        ListingSearchFilter filter, CancellationToken ct = default) =>
        await Matching(filter).ToListAsync(ct);

    // The filters shared by SearchAsync and GetSearchCandidatesAsync. Domain properties computed in C#
    // (Listing.IsComplete, Money.Amount, Member.IsStudentVerified) do not translate to SQL, so their
    // rules are written on the columns; the casts read the column behind a value converter.
    private IQueryable<Listing> Matching(ListingSearchFilter filter)
    {
        // The domain never publishes a listing without these three, but a row changed outside it (a manual
        // fix, an old draft) must not make the whole search fail.
        var query = db.Listings
            .AsNoTracking()
            .Where(l => l.Status == ListingStatus.Active
                        && l.Category != null && l.Condition != null && l.Price != null);

        if (filter.ExcludedSellerIds.Count > 0)
        {
            var excluded = filter.ExcludedSellerIds.ToArray();
            query = query.Where(l => !excluded.Contains(l.SellerId));
        }

        if (filter.Category is { } category)
            query = query.Where(l => l.Category == category);
        if (filter.Condition is { } condition)
            query = query.Where(l => l.Condition == condition);
        if (filter.MinPrice is { } minPrice)
            query = query.Where(l => (decimal)(object)l.Price! >= minPrice);
        if (filter.MaxPrice is { } maxPrice)
            query = query.Where(l => (decimal)(object)l.Price! <= maxPrice);
        if (filter.PickupPointId is { } pickupPointId)
            query = query.Where(l => l.PickupPointId == pickupPointId);
        if (filter.VerifiedSellerOnly)
            query = query.Where(l => db.Members.Any(m =>
                m.Id == l.SellerId
                && (m.Role == MemberRole.Admin || ((string)(object)m.Email).EndsWith(Email.StudentDomainSuffix))));

        return query;
    }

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
