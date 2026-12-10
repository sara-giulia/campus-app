namespace CampusMarket.Api.Common.Search;

// Finds the published (Active) listings whose title CLIP vector is closest to a given image CLIP vector,
// through pgvector cosine distance on ListingTitleEmbeddings. Returns one row per listing (titles are
// one-to-one with listings), already ordered by distance. The handler applies blocked/suspended filters
// and dedupes against the visual lane. Never throws: a broken model or vector must not break the search.
public interface IClipTitleSearch
{
    // The nearest title rows for the current model, ordered by distance (best first).
    // `candidates` caps the SQL Take; `minSimilarity` is the cosine similarity floor (1 - distance).
    Task<IReadOnlyList<TitleSearchCandidate>> FindAsync(
        float[] imageEmbedding, int candidates, double minSimilarity, CancellationToken ct);
}

// Distance: the cosine distance (0 = same text, 2 = opposite). Similarity is 1 - Distance.
public sealed record TitleSearchCandidate(Guid ListingId, Guid SellerId, double Distance);
