namespace CampusMarket.Api.Common.Search;

// Where ListingPhotoEmbedding rows are written from a request (CQRS handler). Both the inline indexing in
// UploadPhotoHandler and the background backfill go through this; the EF-Core implementation is in
// Infrastructure/Search/EfListingPhotoEmbeddingStore and uses the same DbContext as the repositories, so
// the row is saved in the same transaction as the Photo row (unit tests use a fake that does not need EF).
public interface IListingPhotoEmbeddingStore
{
    // Adds a new row to the current unit of work. Save happens through IUnitOfWork.CommitAsync, with the
    // rest of the handler's changes; the row is rejected (by the FK on Photos) if the photo is not saved.
    void Add(Guid photoId, Guid listingId, float[] embedding, string model, DateTimeOffset now);
}
