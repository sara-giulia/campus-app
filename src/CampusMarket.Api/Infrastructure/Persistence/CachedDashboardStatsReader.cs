using CampusMarket.Api.Common.Admin;
using Microsoft.Extensions.Caching.Memory;

namespace CampusMarket.Api.Infrastructure.Persistence;

// Decorator around EfDashboardStatsReader: the numbers of one period are counted in the database at most
// every CacheDuration (one entry per period). DashboardCounts.GeneratedAt says when they were counted.
// A local cache is enough because the API runs as a single instance (see CachedSuspensionCheck).
public sealed class CachedDashboardStatsReader(IMemoryCache cache, EfDashboardStatsReader inner) : IDashboardStatsReader
{
    public const string CacheKeyPrefix = "admin:dashboard:";
    public static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    public async Task<DashboardCounts> ReadAsync(
        string period, DateTimeOffset from, DateTimeOffset now, CancellationToken ct)
    {
        var key = CacheKeyPrefix + period;
        if (cache.TryGetValue(key, out DashboardCounts? counts) && counts is not null)
            return counts;

        counts = await inner.ReadAsync(period, from, now, ct);
        cache.Set(key, counts, CacheDuration);
        return counts;
    }
}
