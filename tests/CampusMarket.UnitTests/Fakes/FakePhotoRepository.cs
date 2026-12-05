using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakePhotoRepository : IPhotoRepository
{
    public List<Photo> Items { get; } = new();

    public int UpdateCount { get; private set; }

    public Task AddAsync(Photo photo, CancellationToken ct = default)
    {
        Items.Add(photo);
        return Task.CompletedTask;
    }

    public Task<Photo?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var photo = Items.FirstOrDefault(p => p.Id == id);
        return Task.FromResult(photo);
    }

    public Task<IReadOnlyList<Photo>> GetByListingAsync(Guid listingId, CancellationToken ct = default)
    {
        IReadOnlyList<Photo> snapshot = Items.Where(p => p.ListingId == listingId).ToList();
        return Task.FromResult(snapshot);
    }

    public Task<IReadOnlyDictionary<Guid, Photo>> GetCoversAsync(
        IReadOnlyCollection<Guid> listingIds, CancellationToken ct = default)
    {
        IReadOnlyDictionary<Guid, Photo> covers = Items
            .Where(p => listingIds.Contains(p.ListingId) && !p.IsPlaceholder)
            .GroupBy(p => p.ListingId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(p => p.Position).ThenBy(p => p.CreatedAt).ThenBy(p => p.Id).First());
        return Task.FromResult(covers);
    }

    public Task<int> CountForListingAsync(Guid listingId, CancellationToken ct = default)
    {
        return Task.FromResult(Items.Count(p => p.ListingId == listingId));
    }

    public int CountModelImagesCalls { get; private set; }

    public Task<int> CountModelImagesSinceAsync(DateTimeOffset since, CancellationToken ct = default)
    {
        CountModelImagesCalls++;
        return Task.FromResult(Items.Count(p =>
            p.IsGenerated && p.ContentType != PhotoFormat.Svg.ContentType && p.CreatedAt >= since));
    }

    public void Update(Photo photo)
    {
        // The photo object is shared with Items, so its new Position is already stored.
        UpdateCount++;
    }

    public void Delete(Photo photo)
    {
        Items.Remove(photo);
    }
}
