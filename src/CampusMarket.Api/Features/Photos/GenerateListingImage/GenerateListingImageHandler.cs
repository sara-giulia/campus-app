using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Domain.Reports;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.Photos.GenerateListingImage;

// Makes a picture for an Active listing that has no photo and saves it as a generated photo. The checks
// run again here, because the seller may have added a photo, or hidden or sold the listing, or the spam
// model may have flagged it, while it waited in the queue.
// With an image model (Provider Ollama or Cloudflare) the model is called at most ImageGeneration:DailyLimit
// times per UTC day (DailyImageLimit); past it, and when the model's image cannot be processed, the SVG is
// saved instead. The listing does not wait for the next day: its page is never left empty.
// A model image goes through IPhotoProcessor like an upload: a WebP image and a WebP thumbnail.
// The SVG is only a stand-in (Photo.IsPlaceholder): a listing that has one gets a model image in its place
// (the SVG is deleted), which is how the listings from before the model, and the demo seed, get a real
// picture once a model is set. Without a model image the listing keeps its SVG and nothing is added.
public sealed class GenerateListingImageHandler(
    IListingRepository listings,
    IPhotoRepository photos,
    ICategoryRepository categories,
    IReportRepository reports,
    IImageGenerator generator,
    IFallbackImageGenerator fallback,
    IPhotoProcessor processor,
    IPhotoStorage storage,
    IUnitOfWork unitOfWork,
    IOptions<ImageGenerationOptions> options,
    DailyImageLimit dailyLimit,
    TimeProvider timeProvider)
    : ICommandHandler<GenerateListingImageCommand, PhotoResponse>
{
    private static readonly Error HasPlaceholder =
        Error.Conflict("Photo.ListingHasPhotos", "The listing already has its generated SVG and no model image was made.");

    public async Task<Result<PhotoResponse>> HandleAsync(GenerateListingImageCommand command, CancellationToken ct)
    {
        var listing = await listings.GetByIdAsync(command.ListingId, ct);
        if (listing is null)
            return Result<PhotoResponse>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{command.ListingId}' was not found."));

        // Checked before drawing, so no image is made (and no API is called) for nothing.
        var placeholders = (await photos.GetByListingAsync(listing.Id, ct)).Where(p => p.IsPlaceholder).ToList();
        var existing = await photos.CountForListingAsync(listing.Id, ct) - placeholders.Count;
        var flaggedAsSpam = (await reports.GetPendingByListingAsync(listing.Id, ct)).Any(r => r.IsOpenSpamFlag);
        var listingError = Photo.CheckCanGenerate(listing, existing, flaggedAsSpam);
        if (listingError is not null)
            return Result<PhotoResponse>.Failure(listingError);

        // The name an Admin gave the category; the key itself if the row is missing. CheckCanGenerate let
        // only an Active listing through, so it has a category.
        var categoryKey = listing.Category!.Value;
        var category = await categories.GetByKeyAsync(categoryKey, ct);
        var prompt = new ImagePrompt(
            listing.Title, listing.Description, categoryKey, category?.DisplayName ?? categoryKey.ToString());

        var now = timeProvider.GetUtcNow();
        var hasModel = options.Value.Provider != ImageGenerationOptions.SvgProvider;
        if (placeholders.Count > 0 && !hasModel)
            return Result<PhotoResponse>.Failure(HasPlaceholder);

        var useModel = await CanUseModelAsync(now, ct);
        if (placeholders.Count > 0 && !useModel)
            return Result<PhotoResponse>.Failure(HasPlaceholder);

        var image = useModel
            ? await generator.GenerateAsync(prompt, ct)
            : await fallback.GenerateAsync(prompt, ct);

        if (image.Format != PhotoFormat.Svg)
        {
            var processed = processor.Process(image.Content);
            if (processed.IsSuccess)
                return await SaveModelImageAsync(listing, existing, processed.Value, placeholders, now, ct);

            image = await fallback.GenerateAsync(prompt, ct);
        }

        // The model gave no image: the listing keeps the SVG it already has.
        if (placeholders.Count > 0)
            return Result<PhotoResponse>.Failure(HasPlaceholder);

        // Fails only when the generator gave an empty or too large file.
        var created = Photo.CreateGenerated(listing, existing, image.Content, image.Format, now);
        if (created.IsFailure)
            return Result<PhotoResponse>.Failure(created.Error);

        var photo = created.Value;

        // The file first, as for an upload: a failed save leaves an unused file, never a row without its file.
        await storage.SaveAsync(listing.Id, photo.FileName, image.Content, photo.ContentType, ct);
        return await AddAsync(photo, ct);
    }

    // The Svg provider has no limit. Otherwise the first call of a day (or the first after a restart, which
    // Render does after 15 idle minutes) starts the count from the model images saved since 00:00 UTC.
    private async Task<bool> CanUseModelAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (options.Value.Provider == ImageGenerationOptions.SvgProvider)
            return true;

        var day = DailyImageLimit.StartOfDay(now);
        if (dailyLimit.NeedsStart(day))
            dailyLimit.StartDay(day, await photos.CountModelImagesSinceAsync(day, ct));

        return dailyLimit.TryUse();
    }

    private async Task<Result<PhotoResponse>> SaveModelImageAsync(
        Listing listing, int existing, ProcessedPhoto processed, IReadOnlyList<Photo> placeholders,
        DateTimeOffset now, CancellationToken ct)
    {
        // Fails only when the processed image is empty or too large.
        var created = Photo.CreateGenerated(listing, existing, processed, now);
        if (created.IsFailure)
            return Result<PhotoResponse>.Failure(created.Error);

        var photo = created.Value;
        await storage.SaveAsync(listing.Id, photo.FileName, processed.Image, photo.ContentType, ct);
        await storage.SaveAsync(listing.Id, photo.ThumbnailFileName!, processed.Thumbnail, photo.ContentType, ct);

        // The SVG rows go with the same commit, their files after it (as for a deleted photo).
        foreach (var placeholder in placeholders)
            photos.Delete(placeholder);

        var result = await AddAsync(photo, ct);
        foreach (var placeholder in placeholders)
            await storage.DeleteAsync(listing.Id, placeholder.FileName, ct);

        return result;
    }

    private async Task<Result<PhotoResponse>> AddAsync(Photo photo, CancellationToken ct)
    {
        await photos.AddAsync(photo, ct);
        await unitOfWork.CommitAsync(ct);
        return PhotoResponse.From(photo);
    }
}
