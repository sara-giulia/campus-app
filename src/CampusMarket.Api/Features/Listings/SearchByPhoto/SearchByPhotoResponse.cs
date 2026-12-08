using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings.SearchByPhoto;

// The listings whose photos look most like the uploaded image, the best first. Similarity is the cosine
// between the CLIP vectors (0 to 1), two decimals; the cover photo id is for the frontend to show the thumb.
public sealed record SearchByPhotoResponse(IReadOnlyList<PhotoMatchItem> Items);

public sealed record PhotoMatchItem(
    Guid Id,
    string Title,
    Category Category,
    Condition Condition,
    decimal Price,
    double Similarity,
    Guid? CoverPhotoId);
