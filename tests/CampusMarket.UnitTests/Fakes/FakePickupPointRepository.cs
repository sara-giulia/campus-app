using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakePickupPointRepository : IPickupPointRepository
{
    private static readonly DateTimeOffset DefaultCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public Dictionary<Guid, PickupPoint> Items { get; } = new();

    public int UpdateCount { get; private set; }

    // When true, AddAsync returns false without storing: the only way to reach the
    // Conflict branch, because PickupPoint.Create generates a fresh Id every time.
    public bool RejectAdd { get; set; }

    // Builds and stores a point (active by default), returning its id so tests can reference it.
    public Guid Seed(string name = "Library", PickupPointKind kind = PickupPointKind.Library,
        double latitude = 45.75, double longitude = 21.23, bool isActive = true)
    {
        var point = PickupPoint.Create(name, kind, latitude, longitude, DefaultCreatedAt, isActive).Value;
        Items[point.Id] = point;
        return point.Id;
    }

    public Task<IReadOnlyList<PickupPoint>> GetAllAsync(bool activeOnly, CancellationToken ct = default)
    {
        IEnumerable<PickupPoint> points = Items.Values;
        if (activeOnly)
            points = points.Where(p => p.IsActive);
        IReadOnlyList<PickupPoint> list = points.OrderBy(p => p.Name).ToList();
        return Task.FromResult(list);
    }

    public Task<PickupPoint?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        Items.TryGetValue(id, out var point);
        return Task.FromResult(point);
    }

    public Task<bool> AddAsync(PickupPoint pickupPoint, CancellationToken ct = default)
    {
        if (RejectAdd || Items.ContainsKey(pickupPoint.Id))
            return Task.FromResult(false);

        Items[pickupPoint.Id] = pickupPoint;
        return Task.FromResult(true);
    }

    public void Update(PickupPoint pickupPoint)
    {
        Items[pickupPoint.Id] = pickupPoint;
        UpdateCount++;
    }
}
