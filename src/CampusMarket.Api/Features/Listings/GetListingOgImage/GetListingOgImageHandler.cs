using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.Api.Features.Listings.GetListingOgImage;

// Same visibility as GET /listings/{id}/og. The first photo that is not an SVG (a generated SVG cannot be
// shown by WhatsApp) is turned into a 1200x630 JPEG. NotFound when the listing has no such photo or its
// file is gone; the og page then points to the default picture instead (GetListingShareHandler).
public sealed class GetListingOgImageHandler(
    IListingRepository listings,
    IPhotoRepository photos,
    IMemberRepository members,
    IPhotoStorage storage,
    IShareImageRenderer renderer,
    TimeProvider timeProvider)
    : IQueryHandler<GetListingOgImageQuery, byte[]>
{
    public async Task<Result<byte[]>> HandleAsync(GetListingOgImageQuery query, CancellationToken ct)
    {
        var listing = await listings.GetByIdAsync(query.Id, ct);
        if (listing is null || !listing.IsVisibleTo(query.RequesterId, query.IsAdmin)
            || (!query.IsAdmin && await members.IsSuspendedAsync(listing.SellerId, timeProvider.GetUtcNow(), ct)))
            return NotFound(query.Id);

        var cover = ShareCover(await photos.GetByListingAsync(listing.Id, ct));
        if (cover is null)
            return NotFound(query.Id);

        await using var stream = await storage.OpenReadAsync(listing.Id, cover.FileName, ct);
        if (stream is null)
            return NotFound(query.Id);

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        return renderer.Render(buffer.ToArray());
    }

    // The photo a share preview can show: the first by position that is a real image, not an SVG.
    public static Photo? ShareCover(IEnumerable<Photo> photos) =>
        photos
            .Where(p => p.ContentType != PhotoFormat.Svg.ContentType)
            .OrderBy(p => p.Position)
            .ThenBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .FirstOrDefault();

    private static Result<byte[]> NotFound(Guid id) =>
        Result<byte[]>.Failure(Error.NotFound("Listing.NotFound", $"Listing '{id}' has no image to share."));
}
