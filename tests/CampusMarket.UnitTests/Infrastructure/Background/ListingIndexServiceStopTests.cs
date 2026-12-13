using CampusMarket.Api.Common.Listings;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Background;

// The loop waits on the signal with the stopping token: stopping the app cancels that wait, and the service
// must still end normally (not as a cancelled task). ListingIndexService gets the cache through
// IListingsCache (Common), so Infrastructure does not use Features.
public sealed class ListingIndexServiceStopTests
{
    private static ListingIndexService BuildService(
        ServiceProvider provider, ListingIndexSignal signal, ConcurrentFakeLogger<ListingIndexService> logger) =>
        new(provider.GetRequiredService<IServiceScopeFactory>(), signal, new NoListingsCache(),
            Options.Create(new SemanticSearchOptions()), logger, new StubEmbedder());

    // The embedder is injected (null when the model is not loaded): the service logs off and ends. No
    // ListingIndexer is registered, so a pass would log an error: the single warning proves none ran.
    private static async Task<IReadOnlyList<(LogLevel Level, string Message)>> StartWithoutEmbedderAsync(
        SemanticSearchOptions options)
    {
        await using var provider = new ServiceCollection().BuildServiceProvider();
        var logger = new ConcurrentFakeLogger<ListingIndexService>();
        using var service = new ListingIndexService(
            provider.GetRequiredService<IServiceScopeFactory>(), new ListingIndexSignal(), new NoListingsCache(),
            Options.Create(options), logger);

        await service.StartAsync(CancellationToken.None);

        await BackgroundServiceAssert.EndsNormallyWithoutStopAsync(service);
        return logger.Entries;
    }

    [Fact]
    public async Task Given_NoTextEmbedderAndSearchEnabled_When_Starting_Then_LogsTheMissingFilesAndEnds()
    {
        var options = new SemanticSearchOptions { Enabled = true };

        var entries = await StartWithoutEmbedderAsync(options);

        entries.Should().Equal((LogLevel.Warning,
            $"Search by meaning is off (the model files are missing in {options.FullModelPath}); the search uses the words only"));
    }

    [Fact]
    public async Task Given_NoTextEmbedderAndSearchDisabled_When_Starting_Then_LogsDisabledAndEnds()
    {
        var entries = await StartWithoutEmbedderAsync(new SemanticSearchOptions { Enabled = false });

        entries.Should().Equal((LogLevel.Warning,
            "Search by meaning is off (SemanticSearch:Enabled is false); the search uses the words only"));
    }

    [Fact]
    public async Task Given_ListingIndexServiceWaitingForASignal_When_Stopping_Then_TheServiceEndsNormally()
    {
        // No ListingIndexer is registered: the first pass fails and is only logged, then the loop waits.
        var services = new ServiceCollection();
        await using var provider = services.BuildServiceProvider();
        var logger = new ConcurrentFakeLogger<ListingIndexService>();
        using var service = BuildService(provider, new ListingIndexSignal(), logger);
        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => logger.Entries.Any(e => e.Level == LogLevel.Error))).Should().BeTrue();

        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    // An OperationCanceledException that does not come from the stopping token (an HTTP timeout, say) is not
    // a stop: the catch filter lets it through and the service ends as a cancelled task.
    [Fact]
    public async Task Given_IndexerThrowsOperationCanceledInTheLoop_When_AppIsNotStopping_Then_TheExceptionEndsTheService()
    {
        // The first pass (at start) fails with an ordinary error and is only logged; the pass after the signal
        // gets the OperationCanceledException inside the loop.
        var passes = 0;
        var services = new ServiceCollection();
        services.AddScoped<ListingIndexer>(_ => ++passes == 1
            ? throw new InvalidOperationException("first pass")
            : throw new OperationCanceledException("timeout"));
        await using var provider = services.BuildServiceProvider();
        var signal = new ListingIndexSignal();
        signal.Notify();
        using var service = BuildService(provider, signal, new ConcurrentFakeLogger<ListingIndexService>());

        await service.StartAsync(CancellationToken.None);

        await BackgroundServiceAssert.EndsCancelledWithoutStopAsync(service);
        passes.Should().Be(2);
    }

    // The signal is closed while the app is not stopping: the wait ends with no next signal, the loop ends
    // and the service completes normally.
    [Fact]
    public async Task Given_ListingIndexSignalClosed_When_AppIsNotStopping_Then_TheLoopEndsNormally()
    {
        // No ListingIndexer is registered: every pass fails and is only logged (at start, then after the signal).
        var services = new ServiceCollection();
        await using var provider = services.BuildServiceProvider();
        var signal = new ListingIndexSignal();
        signal.Notify();
        signal.Complete();
        var logger = new ConcurrentFakeLogger<ListingIndexService>();
        using var service = BuildService(provider, signal, logger);

        await service.StartAsync(CancellationToken.None);

        await BackgroundServiceAssert.EndsNormallyWithoutStopAsync(service);
        logger.Entries.Count(e => e.Level == LogLevel.Error).Should().Be(2);
    }

    private sealed class StubEmbedder : ITextEmbedder
    {
        public string ModelName => "stub";

        public float[] EmbedQuery(string query) => [];

        public float[] EmbedListing(string title, string? description) => [];
    }

    private sealed class NoListingsCache : IListingsCache
    {
        public Task ClearAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
