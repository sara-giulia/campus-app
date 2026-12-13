using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Search;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Background;

// Keeps the vectors of the search by photo up to date, off the requests. New photos get their vector
// inline on upload; this service picks up every photo that stayed without one (the model was briefly
// unavailable, a new model is deployed, photos uploaded before the feature existed). The loop and the
// logging live in PeriodicIndexServiceBase. IImageEmbedder is a singleton, registered as NoImageEmbedder
// when CLIP is not loaded; the default null only keeps a host without the ML registrations working.
public sealed class ListingPhotoIndexService(
    IServiceScopeFactory scopeFactory,
    IOptions<IndexingOptions> options,
    ILogger<ListingPhotoIndexService> logger,
    IImageEmbedder? embedder = null)
    : PeriodicIndexServiceBase<ListingPhotoIndexer>(
        scopeFactory, options, logger,
        offMessage: "Search by photo is off (no image embedder registered)",
        indexedMessage: "photos for the search by photo",
        failedMessage: "Indexing photos for the search by photo failed")
{
    protected override bool IsEmbedderReady => embedder is not (null or NoImageEmbedder);
}
