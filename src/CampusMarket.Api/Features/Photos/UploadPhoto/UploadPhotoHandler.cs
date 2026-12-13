using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.Api.Features.Photos.UploadPhoto;

public sealed partial class UploadPhotoHandler(
    IListingRepository listings,
    IPhotoRepository photos,
    IPhotoProcessor processor,
    IPhotoStorage storage,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IImageEmbedder embedder,
    IListingPhotoEmbeddingStore embeddings,
    ILogger<UploadPhotoHandler> logger)
    : ICommandHandler<UploadPhotoCommand, PhotoResponse>
{
    public async Task<Result<PhotoResponse>> HandleAsync(UploadPhotoCommand command, CancellationToken ct)
    {
        var listing = await listings.GetByIdAsync(command.ListingId, ct);
        if (listing is null)
            return Result<PhotoResponse>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{command.ListingId}' was not found."));

        // A generated image only stands in until the seller adds a real photo: it does not count towards
        // the limit and it goes away with this upload.
        var current = await photos.GetByListingAsync(command.ListingId, ct);
        var generated = current.Where(p => p.IsGenerated).ToList();
        var uploadError = Photo.CheckUpload(command.UploaderId, listing, current.Count - generated.Count, command.Content);
        if (uploadError is not null)
            return Result<PhotoResponse>.Failure(uploadError);

        // Made smaller, turned upright and without EXIF before anything is saved, so the GPS location of
        // the upload is never stored anywhere.
        var processed = processor.Process(command.Content);
        if (processed.IsFailure)
            return Result<PhotoResponse>.Failure(processed.Error);

        var photo = Photo.Create(
            listing, processed.Value, timeProvider.GetUtcNow(),
            current.Where(p => !p.IsGenerated).Select(p => p.Position).DefaultIfEmpty(-1).Max() + 1);

        // The files first: if saving the row fails, unused files are left, never a row without its files.
        try
        {
            await storage.SaveAsync(listing.Id, photo.FileName, processed.Value.Image, photo.ContentType, ct);
            await storage.SaveAsync(listing.Id, photo.ThumbnailFileName!, processed.Value.Thumbnail, photo.ContentType, ct);
        }
        // Only what the storage throws for a failed save (IPhotoStorage.SaveAsync): anything else is a bug
        // and must reach the exception handler; a cancelled request is not a storage failure either.
        catch (IOException ex)
        {
            return StorageFailed(photo.Id, listing.Id, ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StorageFailed(photo.Id, listing.Id, ex);
        }

        generated.ForEach(photos.Delete);
        await photos.AddAsync(photo, ct);

        // Index the photo for search by photo in the same transaction: a listing with no vector is not
        // searchable until the backfill picks it up (ListingPhotoIndexer), which is fine; the upload must
        // never fail because of the model.
        var embedded = embedder.Embed(processed.Value.Image);
        if (embedded.IsSuccess)
            embeddings.Add(photo.Id, listing.Id, embedded.Value, embedder.ModelName, timeProvider.GetUtcNow());
        else if (embedded.Error.Code != NoImageEmbedder.Unavailable.Code)
            LogEmbedFailed(logger, photo.Id, embedded.Error.Code, embedded.Error.Message);

        await unitOfWork.CommitAsync(ct);

        // The generated files only after the save, so a failed save never leaves a row without its file. Not
        // cancelled any more: the photo is already saved.
        foreach (var old in generated)
        {
            await storage.DeleteAsync(listing.Id, old.FileName, CancellationToken.None);
            // An AI illustration has a thumbnail too; the SVG has none.
            if (old.ThumbnailFileName is not null)
                await storage.DeleteAsync(listing.Id, old.ThumbnailFileName, CancellationToken.None);
        }

        return PhotoResponse.From(photo);
    }

    // Same answer as before the log was added: 503 Photo.StorageFailed, the details stay in the log.
    private Result<PhotoResponse> StorageFailed(Guid photoId, Guid listingId, Exception exception)
    {
        LogStorageFailed(logger, photoId, listingId, exception);
        return Result<PhotoResponse>.Failure(
            Error.Validation("Photo.StorageFailed", "The photo could not be saved. Try again later."));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Photo {PhotoId} saved without a search-by-photo vector ({Code}: {Reason}); backfill will pick it up")]
    private static partial void LogEmbedFailed(ILogger logger, Guid photoId, string code, string reason);

    // Warning: the client gets 503 and can try again; the exception keeps the details server-side.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Photo {PhotoId} of listing {ListingId} could not be stored")]
    private static partial void LogStorageFailed(ILogger logger, Guid photoId, Guid listingId, Exception exception);
}
