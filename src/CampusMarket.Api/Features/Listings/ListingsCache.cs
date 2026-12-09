using CampusMarket.Api.Common.Listings;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Listings;

// The search results are cached under this tag; every endpoint that changes a listing clears it.
// The instance (IListingsCache) is for the Infrastructure services, which must not use Features.
public sealed class ListingsCache(IOutputCacheStore store) : IListingsCache
{
    public const string Tag = "listings";

    public static Task ClearAsync(IOutputCacheStore cache, CancellationToken ct) =>
        cache.EvictByTagAsync(Tag, ct).AsTask();

    public Task ClearAsync(CancellationToken ct) => ClearAsync(store, ct);
}
