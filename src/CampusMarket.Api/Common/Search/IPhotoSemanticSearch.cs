namespace CampusMarket.Api.Common.Search;

// Finds the published (Active) listings whose photos look most like a given image (CLIP vector),
// through pgvector cosine distance on ListingPhotoEmbeddings. Returns one row per matching photo,
// not grouped by listing: the caller (SearchByPhotoHandler) applies its own grouping, blocked and
// suspended filters, and pagination. Never throws: a broken model or vector must not break the search.
public interface IPhotoSemanticSearch
{
    // The nearest photo rows for the current model, ordered by distance (best first).
    // `candidates` caps the SQL Take; `minSimilarity` is the cosine similarity floor (1 - distance).
    Task<IReadOnlyList<PhotoSearchCandidate>> FindAsync(
        float[] imageEmbedding, int candidates, double minSimilarity, CancellationToken ct);
}

// Distance: the cosine distance (0 = same photo, 2 = opposite). Similarity is 1 - Distance.
public sealed record PhotoSearchCandidate(Guid ListingId, Guid SellerId, double Distance);
