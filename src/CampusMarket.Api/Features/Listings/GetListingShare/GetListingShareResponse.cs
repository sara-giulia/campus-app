namespace CampusMarket.Api.Features.Listings.GetListingShare;

// What the "Share" button needs: an absolute URL that opens the listing page (CanonicalUrl, the thing
// that gets copied to the clipboard), the title and price (shown next to the "copied" toast), an absolute
// image URL for a social preview, and an optional description. OgUrl is the API URL that renders the
// Open Graph HTML; social scrapers that follow the canonical URL eventually read that page.
public sealed record GetListingShareResponse(
    Guid Id,
    string Title,
    decimal Price,
    string CanonicalUrl,
    string OgUrl,
    string? ImageUrl,
    string? Description);
