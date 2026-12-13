namespace CampusMarket.Api.Common.Storage;

// Where the photo files live. A file is found by its listing and its name ("<listingId>/<fileName>"), the
// same key on the local disk (LocalPhotoStorage) and in a bucket (an S3/R2 storage), so deleting a listing
// removes all its files at once. The database keeps only the file names. Every call is async, because a
// bucket is reached over the network.
public interface IPhotoStorage
{
    // contentType is kept by a bucket and sent back with the file; the disk does not need it.
    // A failed save throws IOException (or UnauthorizedAccessException for a disk without write access),
    // whatever the storage behind it, so the callers catch only those; a cancelled call throws
    // OperationCanceledException.
    Task SaveAsync(Guid listingId, string fileName, byte[] content, string contentType, CancellationToken ct = default);

    // Null when the file is not there.
    Task<Stream?> OpenReadAsync(Guid listingId, string fileName, CancellationToken ct = default);

    // Nothing happens when the file is not there.
    Task DeleteAsync(Guid listingId, string fileName, CancellationToken ct = default);

    // Removes every file of the listing; nothing happens when it has none.
    Task DeleteListingAsync(Guid listingId, CancellationToken ct = default);

    // Public URL a browser can load directly (a Supabase public bucket). Null when the storage is only
    // reachable through OpenReadAsync (local disk, test fakes). GetPhotoFileEndpoint uses this to answer
    // a 302 instead of streaming the file through the API, so the browser downloads it from the bucket.
    string? TryGetPublicUrl(Guid listingId, string fileName);
}
