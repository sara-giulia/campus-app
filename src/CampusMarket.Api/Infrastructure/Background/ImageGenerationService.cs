using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Features.Photos;
using CampusMarket.Api.Features.Photos.GenerateListingImage;

namespace CampusMarket.Api.Infrastructure.Background;

// Makes the generated images one by one, off the request: publishing a listing only puts its id in the
// queue. At start it also queues every Active listing that the spam model has not flagged (the handler
// skips the ones that have a photo and checks the flag again), so listings published before a restart,
// and the demo seed on Render, get their picture too; with a model, one that has only the SVG gets the
// model's image in its place.
// Registered only when ImageGeneration:Enabled is true.
public sealed partial class ImageGenerationService(
    IServiceScopeFactory scopeFactory,
    IImageGenerationQueue queue,
    ILogger<ImageGenerationService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await QueueActiveListingsAsync(stoppingToken);

        // When the app stops the queue is closed and the wait for the next id is cancelled: the loop ends
        // after the image it is making, and stopping is a normal end (not a cancelled task).
        await using var stopping = stoppingToken.Register(queue.Complete);
        try
        {
            var enumerator = queue.ReadAllAsync().WithCancellation(stoppingToken).GetAsyncEnumerator();
            try
            {
                while (await enumerator.MoveNextAsync())
                {
                    var listingId = enumerator.Current;
                    await GenerateAsync(listingId, stoppingToken);
                }
            }
            finally
            {
                await enumerator.DisposeAsync();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    private async Task QueueActiveListingsAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var listings = await scope.ServiceProvider.GetRequiredService<IListingRepository>().GetAllAsync(ct);
        var reports = await scope.ServiceProvider.GetRequiredService<IReportRepository>().GetAllAsync(ct);
        var flagged = reports.Where(r => r.FlagsSpam).Select(r => r.ListingId).ToHashSet();

        foreach (var listing in listings.Where(l => l.Status == ListingStatus.Active && !flagged.Contains(l.Id)))
            queue.Enqueue(listing.Id);
    }

    private async Task GenerateAsync(Guid listingId, CancellationToken ct)
    {
        // The handler is Scoped (it uses the DbContext): one scope per image.
        using var scope = scopeFactory.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<ICommandHandler<GenerateListingImageCommand, PhotoResponse>>();

        try
        {
            var result = await handler.HandleAsync(new GenerateListingImageCommand(listingId), ct);
            if (result.IsSuccess)
                LogGenerated(logger, listingId, result.Value.ContentType);
            else
                LogSkipped(logger, listingId, result.Error.Code);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // One failed image must not stop the others.
            LogFailed(logger, listingId, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Generated image ({ContentType}) for listing {ListingId}")]
    private static partial void LogGenerated(ILogger logger, Guid listingId, string contentType);

    // Not an error: the listing got a photo, was hidden or sold, or was deleted while it waited.
    [LoggerMessage(Level = LogLevel.Debug, Message = "No image generated for listing {ListingId}: {Code}")]
    private static partial void LogSkipped(ILogger logger, Guid listingId, string code);

    [LoggerMessage(Level = LogLevel.Error, Message = "Image generation failed for listing {ListingId}")]
    private static partial void LogFailed(ILogger logger, Guid listingId, Exception exception);
}
