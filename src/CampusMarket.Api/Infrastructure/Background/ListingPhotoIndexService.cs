using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Search;

namespace CampusMarket.Api.Infrastructure.Background;

// Keeps the vectors of the search by photo up to date, off the requests. New photos get their vector
// inline on upload; this service picks up every photo that stayed without one (the model was briefly
// unavailable, a new model is deployed, photos uploaded before the feature existed). The loop and the
// logging live in PeriodicIndexServiceBase.
public sealed class ListingPhotoIndexService(
    IServiceProvider services,
    IServiceScopeFactory scopeFactory,
    ILogger<ListingPhotoIndexService> logger)
    : PeriodicIndexServiceBase<ListingPhotoIndexer>(
        services, scopeFactory, logger,
        offMessage: "Search by photo is off (no image embedder registered)",
        indexedMessage: "photos for the search by photo",
        failedMessage: "Indexing photos for the search by photo failed")
{
    protected override bool IsEmbedderReady(IServiceProvider services) =>
        services.GetService<IImageEmbedder>() is not (null or NoImageEmbedder);
}
