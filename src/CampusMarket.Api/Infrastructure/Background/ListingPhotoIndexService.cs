using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Search;

namespace CampusMarket.Api.Infrastructure.Background;

// Keeps the vectors of the search by photo up to date, off the requests. New photos get their vector
// inline on upload; this service picks up every photo that stayed without one (the model was briefly
// unavailable, a new model is deployed, photos uploaded before the feature existed). The loop lives in
// PeriodicIndexServiceBase; this class only names the embedder, the indexer and the log lines.
public sealed partial class ListingPhotoIndexService(
    IServiceProvider services,
    IServiceScopeFactory scopeFactory,
    ILogger<ListingPhotoIndexService> logger)
    : PeriodicIndexServiceBase<ListingPhotoIndexer>(services, scopeFactory)
{
    protected override bool IsEmbedderReady(IServiceProvider services) =>
        services.GetService<IImageEmbedder>() is not (null or NoImageEmbedder);

    protected override Task<int> RunIndexerAsync(ListingPhotoIndexer indexer, CancellationToken ct) =>
        indexer.IndexPendingAsync(ct);

    protected override void OnOff() => LogOff(logger);
    protected override void OnIndexed(int count) => LogIndexed(logger, count);
    protected override void OnFailed(Exception exception) => LogFailed(logger, exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Search by photo is off (no image embedder registered)")]
    private static partial void LogOff(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Indexed {Count} photos for the search by photo")]
    private static partial void LogIndexed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Indexing photos for the search by photo failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
