using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Persistence;

namespace CampusMarket.Api.Infrastructure.Search;

// IListingPhotoEmbeddingStore over the shared DbContext: the row joins the handler's own changes and is
// saved by IUnitOfWork.CommitAsync. Only used by the request path (UploadPhotoHandler); the background
// backfill (ListingPhotoIndexer) talks to the DbContext directly because it can update an existing row.
public sealed class EfListingPhotoEmbeddingStore(CampusMarketDbContext db) : IListingPhotoEmbeddingStore
{
    public void Add(Guid photoId, Guid listingId, float[] embedding, string model, DateTimeOffset now) =>
        db.ListingPhotoEmbeddings.Add(ListingPhotoEmbedding.Create(photoId, listingId, embedding, model, now));
}
