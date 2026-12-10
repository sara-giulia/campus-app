using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Search;

namespace CampusMarket.Api.Infrastructure.Background;

// Keeps the title CLIP vectors up to date, off the requests. Titles change less often than listings are
// published, so a simple periodic timer is enough — no dedicated signal. Without IClipTextEmbedder the
// service logs once and returns (the title lane of the search by photo is off). The loop and the logging
// live in PeriodicIndexServiceBase.
public sealed class ListingTitleIndexService(
    IServiceProvider services,
    IServiceScopeFactory scopeFactory,
    ILogger<ListingTitleIndexService> logger)
    : PeriodicIndexServiceBase<ListingTitleIndexer>(
        services, scopeFactory, logger,
        offMessage: "Search by title from a photo is off (no CLIP text embedder registered)",
        indexedMessage: "titles for the search by photo (title lane)",
        failedMessage: "Indexing titles for the search by photo failed")
{
    protected override bool IsEmbedderReady(IServiceProvider services) =>
        services.GetService<IClipTextEmbedder>() is not null;
}
