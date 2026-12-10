using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.Listings;
using CampusMarket.Api.Features.Listings.ExpireListings;
using CampusMarket.UnitTests.Fakes;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Listings.ExpireListings;

// One run of ListingExpiryService (the one at start): the handler's answer decides the log and whether the
// cached search results are cleared. The loop itself is tested in PeriodicExpiryServiceTests.
public sealed class ListingExpiryServiceTests
{
    private readonly FakeExpireListingsHandler _handler = new();
    private readonly RecordingOutputCache _cache = new();
    private readonly ConcurrentFakeLogger<ListingExpiryService> _logger = new();
    private readonly TickingTimeProvider _time = new();

    private async Task RunOnceAsync(TimeSpan? interval = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICommandHandler<ExpireListingsCommand, int>>(_handler);
        services.AddSingleton<IOutputCacheStore>(_cache);
        await using var provider = services.BuildServiceProvider();
        var options = Options.Create(new ListingExpiryOptions { Interval = interval ?? TimeSpan.FromHours(1) });
        using var service = new ListingExpiryService(provider.GetRequiredService<IServiceScopeFactory>(), options, _time, _logger);

        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => _handler.Calls == 1)).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Given_ListingsExpired_When_Running_Then_ClearsTheListingsCacheAndLogsTheCount()
    {
        _handler.Result = 2;

        await RunOnceAsync();

        _cache.EvictedTags.Should().Equal(ListingsCache.Tag);
        _logger.Entries.Should().Equal(
            (LogLevel.Information, "ListingExpiryService started; running every 01:00:00."),
            (LogLevel.Information, "ListingExpiryService expired 2 listing(s)."));
    }

    [Fact]
    public async Task Given_NothingExpired_When_Running_Then_CacheIsKeptAndOnlyTheStartIsLogged()
    {
        _handler.Result = 0;

        await RunOnceAsync();

        _cache.EvictedTags.Should().BeEmpty();
        _logger.Entries.Should().Equal((LogLevel.Information, "ListingExpiryService started; running every 01:00:00."));
    }

    [Fact]
    public async Task Given_HandlerFails_When_Running_Then_LogsTheErrorAndKeepsTheCache()
    {
        _handler.Result = Result<int>.Failure(Error.Validation("Listing.Broken", "Something went wrong."));

        await RunOnceAsync();

        _cache.EvictedTags.Should().BeEmpty();
        _logger.Entries.Should().Equal(
            (LogLevel.Information, "ListingExpiryService started; running every 01:00:00."),
            (LogLevel.Error, "ListingExpiryService run failed: Listing.Broken Something went wrong."));
    }

    [Fact]
    public async Task Given_ConfiguredInterval_When_Running_Then_TheTimerUsesIt()
    {
        await RunOnceAsync(TimeSpan.FromMinutes(10));

        _time.Periods.Should().Equal(TimeSpan.FromMinutes(10));
        _logger.Entries.Should().Contain((LogLevel.Information, "ListingExpiryService started; running every 00:10:00."));
    }

    [Fact]
    public void Given_NewOptions_When_Reading_Then_EnabledEveryHourInTheListingExpirySection()
    {
        var options = new ListingExpiryOptions();

        ListingExpiryOptions.SectionName.Should().Be("ListingExpiry");
        options.Enabled.Should().BeTrue();
        options.Interval.Should().Be(TimeSpan.FromHours(1));
    }

    private sealed class FakeExpireListingsHandler : ICommandHandler<ExpireListingsCommand, int>
    {
        private int _calls;

        public Result<int> Result { get; set; } = 0;

        public int Calls => Volatile.Read(ref _calls);

        public Task<Result<int>> HandleAsync(ExpireListingsCommand command, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            return Task.FromResult(Result);
        }
    }

    private sealed class RecordingOutputCache : IOutputCacheStore
    {
        public List<string> EvictedTags { get; } = [];

        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
        {
            EvictedTags.Add(tag);
            return ValueTask.CompletedTask;
        }

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }
}
