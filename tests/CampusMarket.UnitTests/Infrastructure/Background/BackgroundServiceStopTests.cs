using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.Images;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.UnitTests.Fakes;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Background;

// The loops of the background services wait on their queue with the stopping token: stopping the app
// cancels that wait, and the service must still end normally (not as a cancelled task).
public sealed class BackgroundServiceStopTests
{
    [Fact]
    public async Task Given_ImageGenerationServiceWaitingOnAnEmptyQueue_When_Stopping_Then_TheServiceEndsNormally()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IListingRepository>(new FakeListingRepository());
        services.AddSingleton<IReportRepository>(new FakeReportRepository());
        await using var provider = services.BuildServiceProvider();
        var queue = new ImageGenerationQueue(Options.Create(new ImageGenerationOptions { Enabled = true }));
        using var service = new ImageGenerationService(
            provider.GetRequiredService<IServiceScopeFactory>(), queue, new ConcurrentFakeLogger<ImageGenerationService>());
        await service.StartAsync(CancellationToken.None);

        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task Given_ListingIndexServiceWaitingForASignal_When_Stopping_Then_TheServiceEndsNormally()
    {
        // No ListingIndexer is registered: the first pass fails and is only logged, then the loop waits.
        var services = new ServiceCollection();
        services.AddSingleton<ITextEmbedder>(new StubEmbedder());
        await using var provider = services.BuildServiceProvider();
        var logger = new ConcurrentFakeLogger<ListingIndexService>();
        using var service = new ListingIndexService(
            provider, provider.GetRequiredService<IServiceScopeFactory>(), new ListingIndexSignal(), new NoOutputCache(),
            Options.Create(new SemanticSearchOptions()), logger);
        await service.StartAsync(CancellationToken.None);
        (await TranslationTestHost.WaitUntilAsync(() => logger.Entries.Any(e => e.Level == LogLevel.Error))).Should().BeTrue();

        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    private sealed class StubEmbedder : ITextEmbedder
    {
        public string ModelName => "stub";

        public float[] EmbedQuery(string query) => [];

        public float[] EmbedListing(string title, string? description) => [];
    }

    private sealed class NoOutputCache : IOutputCacheStore
    {
        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }
}
