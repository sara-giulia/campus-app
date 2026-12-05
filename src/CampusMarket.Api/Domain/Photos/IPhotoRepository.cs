namespace CampusMarket.Api.Domain.Photos;

public interface IPhotoRepository
{
    /// <summary>
    /// Adds a photo. Saved by IUnitOfWork.CommitAsync.
    /// </summary>
    Task AddAsync(Photo photo, CancellationToken ct = default);

    /// <summary>
    /// The photo, or null.
    /// </summary>
    Task<Photo?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// A snapshot of the photos of a listing, in no particular order.
    /// </summary>
    Task<IReadOnlyList<Photo>> GetByListingAsync(Guid listingId, CancellationToken ct = default);

    /// <summary>
    /// The cover of each of these listings (its first photo by Position, an image model's picture included,
    /// never a placeholder SVG), in one query. A listing without such a photo is not in the result.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, Photo>> GetCoversAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken ct = default);

    /// <summary>
    /// How many photos the listing has.
    /// </summary>
    Task<int> CountForListingAsync(Guid listingId, CancellationToken ct = default);

    /// <summary>
    /// How many images an image model made (generated photos that are not SVG) since this time; the
    /// daily limit (DailyImageLimit) starts from it after a restart.
    /// </summary>
    Task<int> CountModelImagesSinceAsync(DateTimeOffset since, CancellationToken ct = default);

    /// <summary>
    /// Saves the changes of a photo (its Position). Saved by IUnitOfWork.CommitAsync.
    /// </summary>
    void Update(Photo photo);

    /// <summary>
    /// Removes the photo. Saved by IUnitOfWork.CommitAsync.
    /// </summary>
    void Delete(Photo photo);
}
