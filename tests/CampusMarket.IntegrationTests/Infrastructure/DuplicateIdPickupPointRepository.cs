using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Infrastructure.Persistence;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Behaves like EfPickupPointRepository, but AddAsync always answers that the id is already taken.
public sealed class DuplicateIdPickupPointRepository(CampusMarketDbContext db) : IPickupPointRepository
{
    private readonly EfPickupPointRepository _inner = new(db);

    public Task<bool> AddAsync(PickupPoint pickupPoint, CancellationToken ct = default) => Task.FromResult(false);

    public Task<IReadOnlyList<PickupPoint>> GetAllAsync(bool activeOnly, CancellationToken ct = default) =>
        _inner.GetAllAsync(activeOnly, ct);

    public Task<PickupPoint?> GetByIdAsync(Guid id, CancellationToken ct = default) => _inner.GetByIdAsync(id, ct);

    public void Update(PickupPoint pickupPoint) => _inner.Update(pickupPoint);
}
