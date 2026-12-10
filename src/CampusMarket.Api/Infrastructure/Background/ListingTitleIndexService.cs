using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Search;

namespace CampusMarket.Api.Infrastructure.Background;

// Keeps the title CLIP vectors up to date, off the requests. Titles change less often than listings are
// published, so a simple periodic timer is enough — no dedicated signal. Without IClipTextEmbedder the
// service logs once and returns (the title lane of the search by photo is off). The loop lives in
// PeriodicIndexServiceBase; this class only names the embedder, the indexer and the log lines.
public sealed partial class ListingTitleIndexService(
    IServiceProvider services,
    IServiceScopeFactory scopeFactory,
    ILogger<ListingTitleIndexService> logger)
    : PeriodicIndexServiceBase<ListingTitleIndexer>(services, scopeFactory)
{
    protected override bool IsEmbedderReady(IServiceProvider services) =>
        services.GetService<IClipTextEmbedder>() is not null;

    protected override Task<int> RunIndexerAsync(ListingTitleIndexer indexer, CancellationToken ct) =>
        indexer.IndexPendingAsync(ct);

    protected override void OnOff() => LogOff(logger);
    protected override void OnIndexed(int count) => LogIndexed(logger, count);
    protected override void OnFailed(Exception exception) => LogFailed(logger, exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Search by title from a photo is off (no CLIP text embedder registered)")]
    private static partial void LogOff(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Indexed {Count} titles for the search by photo (title lane)")]
    private static partial void LogIndexed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Indexing titles for the search by photo failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
