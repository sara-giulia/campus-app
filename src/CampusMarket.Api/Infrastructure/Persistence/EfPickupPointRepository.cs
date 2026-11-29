using CampusMarket.Api.Domain.PickupPoints;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfPickupPointRepository(CampusMarketDbContext db) : IPickupPointRepository
{
    public async Task<IReadOnlyList<PickupPoint>> GetAllAsync(bool activeOnly, CancellationToken ct = default)
    {
        var query = db.PickupPoints.AsNoTracking().AsQueryable();
        if (activeOnly)
            query = query.Where(p => p.IsActive);

        return await query.OrderBy(p => p.Name).ToListAsync(ct);
    }

    public Task<PickupPoint?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.PickupPoints.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<bool> AddAsync(PickupPoint pickupPoint, CancellationToken ct = default)
    {
        var exists = await db.PickupPoints.AnyAsync(p => p.Id == pickupPoint.Id, ct);
        if (exists)
            return false;

        db.PickupPoints.Add(pickupPoint);
        return true;
    }

    public void Update(PickupPoint pickupPoint) => db.PickupPoints.Update(pickupPoint);
}
