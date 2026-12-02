using Microsoft.Extensions.Internal;

namespace CampusMarket.IntegrationTests.Infrastructure;

// The clock of the host's IMemoryCache (MemoryCacheOptions.Clock), read from a TimeProvider: with the
// ManualTimeProvider of a test, a cache entry expires when the test moves the clock, without waiting.
public sealed class TimeProviderCacheClock(TimeProvider timeProvider) : ISystemClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}
