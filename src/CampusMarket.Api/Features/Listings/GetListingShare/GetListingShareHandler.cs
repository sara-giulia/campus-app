using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.Listings.GetListingShare;

// Same visibility as GET /listings/{id}: a draft is private to its seller and an Admin, and the listing
// of a suspended member only shows up for an Admin. Everyone else gets NotFound.
// The URLs are built from FrontendOptions.BaseUrl: the SPA and the API share the same origin in
// Production (the SPA lives under wwwroot in the API), and the dev base (localhost:5173) is only used
// by the frontend while coding.
public sealed class GetListingShareHandler(
    IListingRepository listings,
    IPhotoRepository photos,
    IMemberRepository members,
    IOptions<FrontendOptions> frontendOptions,
    TimeProvider timeProvider)
    : IQueryHandler<GetListingShareQuery, GetListingShareResponse>
{
    public const string DefaultImageFileName = "og-default.png";

    public async Task<Result<GetListingShareResponse>> HandleAsync(GetListingShareQuery query, CancellationToken ct)
    {
        var listing = await listings.GetByIdAsync(query.Id, ct);
        if (listing is null || !listing.IsVisibleTo(query.RequesterId, query.IsAdmin)
            || (!query.IsAdmin && await members.IsSuspendedAsync(listing.SellerId, timeProvider.GetUtcNow(), ct)))
            return Result<GetListingShareResponse>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{query.Id}' was not found."));

        var baseUrl = frontendOptions.Value.BaseUrl.TrimEnd('/');
        var canonicalUrl = $"{baseUrl}/listings/{listing.Id}";
        var ogUrl = $"{baseUrl}/api/v1/listings/{listing.Id}/og";

        // WhatsApp and Facebook show neither the SVG of a generated image nor, reliably, the WebP of a
        // stored photo. /og-image returns a 1200x630 JPEG for both cases: the first real photo re-encoded,
        // or a branded card from the listing's title and category when the only picture is an SVG. Only a
        // listing with no picture at all falls back to the site's default (frontend/public/og-default.png).
        var listingPhotos = await photos.GetByListingAsync(listing.Id, ct);
        var imageUrl = listingPhotos.Count > 0
            ? $"{baseUrl}/api/v1/listings/{listing.Id}/og-image"
            : $"{baseUrl}/{DefaultImageFileName}";

        return new GetListingShareResponse(
            listing.Id,
            listing.Title,
            listing.Price?.Amount,
            canonicalUrl,
            ogUrl,
            imageUrl,
            listing.Description);
    }
}
