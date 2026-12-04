namespace CampusMarket.Api.Features.Listings.GetListingShare;

// What the "Share" button needs: OgUrl is what gets copied to the clipboard, so WhatsApp and
// Facebook fetch the server-rendered Open Graph HTML and show a preview card with title, price
// and cover image; a meta-refresh on that page then forwards a human visitor to CanonicalUrl,
// the clean SPA listing URL. Title and Price are shown next to the "copied" toast; ImageUrl and
// Description are kept on the response so future callers (e.g. a native Web Share sheet) can
// reuse them without a second round-trip.
public sealed record GetListingShareResponse(
    Guid Id,
    string Title,
    // Null only for a draft saved without a price.
    decimal? Price,
    string CanonicalUrl,
    string OgUrl,
    string? ImageUrl,
    string? Description);
