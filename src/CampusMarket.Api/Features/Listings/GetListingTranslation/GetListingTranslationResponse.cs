namespace CampusMarket.Api.Features.Listings.GetListingTranslation;

// IsOriginal: the listing was already written in the requested language, so Title and Description are
// the original ones.
public sealed record GetListingTranslationResponse(
    Guid ListingId,
    string Language,
    string Title,
    string? Description,
    string SourceLanguage,
    bool IsOriginal);
