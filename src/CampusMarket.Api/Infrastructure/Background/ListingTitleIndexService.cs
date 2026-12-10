using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Search;

namespace CampusMarket.Api.Infrastructure.Background;

// Keeps the title CLIP vectors up to date, off the requests. Runs one pass at start, then one every Period
// while the app is alive: titles change less often than listings are published (an edit is rare), so a
// simple periodic timer is enough — no dedicated signal. Without IClipTextEmbedder the service logs once
// and returns (the title lane of the search by photo is off).
public sealed partial class ListingTitleIndexService(
    IServiceProvider services,
    IServiceScopeFactory scopeFactory,
    ILogger<ListingTitleIndexService> logger)
    : BackgroundService
{
    // A listing edit, a publish and the model name roll together within a few minutes; keeping the index
    // in sync at that cadence is fine for a search feature. Tests shorten it so the periodic tick fires
    // within the test timeout.
    internal static TimeSpan Period { get; set; } = TimeSpan.FromMinutes(1);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (services.GetService<IClipTextEmbedder>() is null)
        {
            LogOff(logger);
            return Task.CompletedTask;
        }
        return PeriodicIndexing.RunAsync(Period, IndexAsync, stoppingToken);
    }

    private Task IndexAsync(CancellationToken ct) =>
        PeriodicIndexing.IndexInScopeAsync<ListingTitleIndexer>(
            scopeFactory,
            (indexer, token) => indexer.IndexPendingAsync(token),
            count => LogIndexed(logger, count),
            ex => LogFailed(logger, ex),
            ct);

    [LoggerMessage(Level = LogLevel.Information, Message = "Search by title from a photo is off (no CLIP text embedder registered)")]
    private static partial void LogOff(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Indexed {Count} titles for the search by photo (title lane)")]
    private static partial void LogIndexed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Indexing titles for the search by photo failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
