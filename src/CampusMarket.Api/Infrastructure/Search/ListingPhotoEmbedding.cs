using Pgvector;

namespace CampusMarket.Api.Infrastructure.Search;

// The CLIP vector of one photo of a listing (table ListingPhotoEmbeddings, column vector(512) of pgvector).
// Not part of the domain: only the search by photo uses it. One row per Photo; the row is removed with its
// photo (cascade), and the whole listing's rows go away with the listing.
// Model says which model made the vector: when the model changes, the row no longer matches and
// ListingPhotoIndexer makes it again.
public sealed class ListingPhotoEmbedding
{
    public Guid PhotoId { get; private set; }
    public Guid ListingId { get; private set; }
    public Vector Embedding { get; private set; } = null!;
    public string Model { get; private set; } = string.Empty;
    public DateTimeOffset IndexedAt { get; private set; }

    private ListingPhotoEmbedding() { }

    public static ListingPhotoEmbedding Create(Guid photoId, Guid listingId, float[] embedding, string model, DateTimeOffset now) =>
        new()
        {
            PhotoId = photoId,
            ListingId = listingId,
            Embedding = new Vector(embedding),
            Model = model,
            IndexedAt = now
        };

    public void Replace(float[] embedding, string model, DateTimeOffset now)
    {
        Embedding = new Vector(embedding);
        Model = model;
        IndexedAt = now;
    }
}
