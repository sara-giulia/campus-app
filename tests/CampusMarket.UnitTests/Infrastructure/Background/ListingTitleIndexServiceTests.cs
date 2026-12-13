using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Background;

// The CLIP text embedder is injected (null when it is not registered) and the period comes from
// IndexingOptions, so each test sets its own values without touching the other tests.
public sealed class ListingTitleIndexServiceTests
{
    private const string FailedMessage = "Indexing titles for the search by photo failed";

    private readonly ConcurrentFakeLogger<ListingTitleIndexService> _logger = new();

    private ListingTitleIndexService BuildService(
        ServiceProvider provider, IClipTextEmbedder? embedder, IndexingOptions? options = null) =>
        new(provider.GetRequiredService<IServiceScopeFactory>(), Options.Create(options ?? new IndexingOptions()), _logger, embedder);

    private int FailedCount() =>
        _logger.Entries.Count(e => e.Level == LogLevel.Error && e.Message == FailedMessage);

    // A failing indexer: if the service ran a pass, it would log an error.
    private static ServiceProvider ProviderWithFailingIndexer()
    {
        var services = new ServiceCollection();
        services.AddScoped<ListingTitleIndexer>(_ => throw new InvalidOperationException("db down"));
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Given_NoClipTextEmbedderRegistered_When_Starting_Then_LogsOffAndStopsImmediately()
    {
        await using var provider = ProviderWithFailingIndexer();
        using var service = BuildService(provider, embedder: null);

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
        _logger.Entries.Should().Equal(
            (LogLevel.Information, "Search by title from a photo is off (no CLIP text embedder registered)"));
    }

    [Fact]
    public async Task Given_IndexerThrowsOnFirstPass_When_Starting_Then_LogsFailedAndKeepsLooping()
    {
        await using var provider = ProviderWithFailingIndexer();
        using var service = BuildService(provider, new FakeClipTextEmbedder());

        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => FailedCount() >= 1)).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);

        FailedCount().Should().Be(1);
        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task Given_IndexerThrowsOperationCancelledInLoop_When_Stopping_Then_EndsNormally()
    {
        await using var provider = ProviderWithFailingIndexer();
        using var service = BuildService(provider, new FakeClipTextEmbedder());

        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => FailedCount() >= 1)).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    // A short Period in the options makes the periodic timer fire within the test, which covers the loop
    // body after the first pass.
    [Fact]
    public async Task Given_ShortPeriod_When_TimerTicks_Then_RunsIndexAsyncAgain()
    {
        await using var provider = ProviderWithFailingIndexer();
        using var service = BuildService(
            provider, new FakeClipTextEmbedder(), new IndexingOptions { Period = TimeSpan.FromMilliseconds(20) });

        await service.StartAsync(CancellationToken.None);
        var sawTwo = await BackgroundServiceAssert.WaitUntilAsync(() => FailedCount() >= 2);
        await service.StopAsync(CancellationToken.None);

        sawTwo.Should().BeTrue("the periodic timer must tick and run IndexAsync a second time");
        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }
}
