namespace CampusMarket.Api.Infrastructure.Background;

// Marker for indexers the periodic service drives; both ListingTitleIndexer and ListingPhotoIndexer
// implement it with their IndexPendingAsync method, so the base class can call them directly.
public interface IPendingIndexer
{
    Task<int> IndexPendingAsync(CancellationToken ct);
}
