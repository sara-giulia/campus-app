using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings.SearchByPhoto;

// Two lanes, same shape of items:
//   VisualMatches — listings whose photos look most like the uploaded image (CLIP image↔image cosine),
//   TitleMatches  — listings whose title names what is in the image (CLIP image↔text cosine, title lane).
// The frontend renders them as two sections so the person can tell a visual match from a name-based one.
// A listing never appears in both lists: a title-side candidate that is also in the visual list is dropped
// from the title list (the visual signal is the stronger one). Similarity is the cosine (0–1), two decimals.
public sealed record SearchByPhotoResponse(
    IReadOnlyList<PhotoMatchItem> VisualMatches,
    IReadOnlyList<PhotoMatchItem> TitleMatches);

public sealed record PhotoMatchItem(
    Guid Id,
    string Title,
    Category Category,
    Condition Condition,
    decimal Price,
    double Similarity,
    Guid? CoverPhotoId);
