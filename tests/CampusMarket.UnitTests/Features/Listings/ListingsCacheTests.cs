using CampusMarket.Api.Common.Listings;
using CampusMarket.Api.Features.Listings;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.UnitTests.Features.Listings;

// ListingsCache clears the cached search results by their tag; the instance is the IListingsCache that the
// Infrastructure services (ListingIndexService) get, so they do not use Features.
public sealed class ListingsCacheTests
{
    [Fact]
    public void Given_Store_When_Creating_Then_IsAnIListingsCache()
    {
        var cache = new ListingsCache(new RecordingOutputCache());

        cache.Should().BeAssignableTo<IListingsCache>();
    }

    [Fact]
    public async Task Given_Instance_When_ClearingThroughTheInterface_Then_EvictsTheListingsTagWithTheToken()
    {
        var store = new RecordingOutputCache();
        var cache = new ListingsCache(store);
        using var cts = new CancellationTokenSource();

        cache.Should().BeAssignableTo<IListingsCache>();
        await ((IListingsCache)cache).ClearAsync(cts.Token);

        store.Evicted.Should().Equal(("listings", cts.Token));
    }

    [Fact]
    public async Task Given_Store_When_ClearingWithTheStaticMethod_Then_EvictsTheListingsTagWithTheToken()
    {
        var store = new RecordingOutputCache();
        using var cts = new CancellationTokenSource();

        await ListingsCache.ClearAsync(store, cts.Token);

        store.Evicted.Should().Equal(("listings", cts.Token));
    }

    [Fact]
    public void Given_Tag_When_Reading_Then_IsListings()
    {
        ListingsCache.Tag.Should().Be("listings");
    }

    private sealed class RecordingOutputCache : IOutputCacheStore
    {
        public List<(string Tag, CancellationToken Token)> Evicted { get; } = [];

        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
        {
            Evicted.Add((tag, cancellationToken));
            return ValueTask.CompletedTask;
        }

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }
}
