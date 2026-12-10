using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Search;

namespace CampusMarket.Api.Infrastructure.Background;

// Keeps the vectors of the search by photo up to date, off the requests. New photos get their vector
// inline on upload; this service picks up every photo that stayed without one (the model was briefly
// unavailable, a new model is deployed, photos uploaded before the feature existed). Runs one pass at
// start and then one every PeriodSeconds while the app is alive.
public sealed partial class ListingPhotoIndexService(
    IServiceProvider services,
    IServiceScopeFactory scopeFactory,
    ILogger<ListingPhotoIndexService> logger)
    : BackgroundService
{
    // A listing's photos are uploaded one after the other; a minute between passes is short enough for the
    // backfill to catch a few photos that the inline embedding missed, and long enough for the service to
    // sleep on a cold database. Tests shorten it so the periodic tick fires within the test timeout.
    internal static TimeSpan Period { get; set; } = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (services.GetService<IImageEmbedder>() is null or NoImageEmbedder)
        {
            LogOff(logger);
            return;
        }

        try
        {
            await IndexAsync(stoppingToken);
            using var timer = new PeriodicTimer(Period);
            // The loop is left only by the cancellation below: WaitForNextTickAsync throws when the token is cancelled.
            while (true)
            {
                await timer.WaitForNextTickAsync(stoppingToken);
                await IndexAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    private async Task IndexAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var indexed = await scope.ServiceProvider.GetRequiredService<ListingPhotoIndexer>().IndexPendingAsync(ct);
            if (indexed > 0)
                LogIndexed(logger, indexed);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Search by photo is off (no image embedder registered)")]
    private static partial void LogOff(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Indexed {Count} photos for the search by photo")]
    private static partial void LogIndexed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Indexing photos for the search by photo failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
