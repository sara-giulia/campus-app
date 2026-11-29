using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.Api.Features.Photos.GetPhotoFile;

public sealed class GetPhotoFileHandler(IPhotoRepository photos, IPhotoStorage storage)
    : IQueryHandler<GetPhotoFileQuery, PhotoFile>
{
    public async Task<Result<PhotoFile>> HandleAsync(GetPhotoFileQuery query, CancellationToken ct)
    {
        var photo = await photos.GetByIdAsync(query.PhotoId, ct);

        // A row whose file is missing (for example a volume that was emptied) is also "not found".
        if (photo is not null)
        {
            var fileName = query.Thumbnail ? photo.ThumbnailFileName ?? photo.FileName : photo.FileName;

            // Storage with public URLs (Supabase, R2): the endpoint 302s to the bucket, so the API does
            // not relay the bytes and the row's existence is enough to answer. A missing file in the
            // bucket then surfaces as its own 404, not through this handler.
            var publicUrl = storage.TryGetPublicUrl(photo.ListingId, fileName);
            if (publicUrl is not null)
                return new PhotoFile(Content: null, ContentType: photo.ContentType, RedirectUrl: publicUrl);

            if (await storage.OpenReadAsync(photo.ListingId, fileName, ct) is { } content)
                return new PhotoFile(content, photo.ContentType);
        }

        return Result<PhotoFile>.Failure(
            Error.NotFound("Photo.NotFound", $"Photo '{query.PhotoId}' was not found."));
    }
}
