using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.Api.Features.Listings.GetListingOgImage;

// Same visibility as GET /listings/{id}/og. When the listing has a real photo (not an SVG, which WhatsApp
// cannot render), the first such photo is turned into a 1200x630 JPEG. When the only picture is an
// AI-generated SVG, a branded 1200x630 JPEG is drawn from the title and the category colours instead. The
// share preview falls through to the default site picture (GetListingShareHandler) only when the listing
// has no picture at all.
public sealed class GetListingOgImageHandler(
    IListingRepository listings,
    IPhotoRepository photos,
    IMemberRepository members,
    ICategoryRepository categories,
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

        var allPhotos = await photos.GetByListingAsync(listing.Id, ct);
        var cover = ShareCover(allPhotos);
        if (cover is not null)
        {
            var photoBytes = await ReadPhotoAsync(storage, listing.Id, cover.FileName, ct);
            return photoBytes is null ? NotFound(query.Id) : renderer.Render(photoBytes);
        }

        // No photo WhatsApp can render, but the listing has at least one SVG illustration: draw a branded card
        // in the category colours so the share preview still shows what the listing is about.
        if (allPhotos.Count == 0)
            return NotFound(query.Id);

        // Only an Active listing gets a generated SVG (Photo.CheckCanGenerate) and a listing that is not a draft
        // always has its category, so a listing with only an SVG has one.
        var cat = listing.Category!.Value;
        var category = await categories.GetByKeyAsync(cat, ct);
        return renderer.RenderBranded(listing.Title, category?.DisplayName ?? cat.ToString(), cat);
    }

    private static async Task<byte[]?> ReadPhotoAsync(IPhotoStorage storage, Guid listingId, string fileName, CancellationToken ct)
    {
        await using var stream = await storage.OpenReadAsync(listingId, fileName, ct);
        if (stream is null)
            return null;

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }

    // The photo a share preview can show from storage: the first by position that is a real image, not an SVG.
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
