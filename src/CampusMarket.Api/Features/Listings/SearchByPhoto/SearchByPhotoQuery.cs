using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Listings.SearchByPhoto;

// Image: an image uploaded by someone looking for similar listings, checked with Photo.CheckImage like any
// upload (at most Photo.MaxSizeBytes + 1 bytes are read). Nothing is saved: the photo is only looked at.
// ViewerId and IsAdmin: for the same visibility rules as the rest of the listings (only Active, not blocked
// by this viewer, not of a suspended seller).
public sealed record SearchByPhotoQuery(byte[] Image, Guid? ViewerId = null, string? Lang = null, bool IsAdmin = false)
    : IQuery<SearchByPhotoResponse>
{
    // How many listings come back at most in the visual list. Chosen the way the other search page sizes are:
    // enough to show a first row on every screen and still cheap for pgvector's HNSW index.
    public const int MaxResults = 24;

    // The number of photo embeddings to pull from the HNSW index before grouping by listing. Larger than
    // MaxResults because a popular object (laptop, book) has many very close photos: looking at only 24
    // photos could return 5-8 distinct listings. 150 is still a few milliseconds on pgvector's HNSW.
    public const int Candidates = 150;

    // Below this cosine similarity the photo is too different from the stored ones to count as a match: the
    // search returns fewer items rather than filling the grid with noise. CLIP ViT-B/32 image embeddings sit
    // in a narrow cone, so cosines between unrelated real-world photos routinely reach 0.50–0.65 (hubness);
    // 0.75 is the point where the same object in a different photo starts to clearly beat random pairs.
    public const double MinSimilarity = 0.75;

    // Title lane: one title row per listing, so Candidates == MaxResults (no grouping needed after). A higher
    // floor than the image↔image case because CLIP image↔text cosines are smaller in absolute value (the two
    // modalities live in the same space but in slightly separate cones); 0.22 is the point where "a photo of
    // <object>" clearly beats random titles on the evaluation set (docs/ml/photo-category.md).
    public const int TitleCandidates = 24;
    public const double TitleMinSimilarity = 0.22;
}
