using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Features.Photos;
using CampusMarket.Api.Features.Photos.GenerateListingImage;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.Images;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.Api.Infrastructure.Translation;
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

    // An OperationCanceledException that does not come from the stopping token (an HTTP timeout in a handler,
    // say) is not a stop: the catch filter lets it through and the service ends as a cancelled task.

    [Fact]
    public async Task Given_ImageHandlerThrowsOperationCanceled_When_AppIsNotStopping_Then_TheExceptionEndsTheService()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IListingRepository>(new FakeListingRepository());
        services.AddSingleton<IReportRepository>(new FakeReportRepository());
        services.AddScoped<ICommandHandler<GenerateListingImageCommand, PhotoResponse>, CancelledImageHandler>();
        await using var provider = services.BuildServiceProvider();
        var queue = new ImageGenerationQueue(Options.Create(new ImageGenerationOptions { Enabled = true }));
        queue.Enqueue(Guid.NewGuid());
        using var service = new ImageGenerationService(
            provider.GetRequiredService<IServiceScopeFactory>(), queue, new ConcurrentFakeLogger<ImageGenerationService>());

        await service.StartAsync(CancellationToken.None);

        await AssertEndsCancelledWithoutStopAsync(service);
    }

    [Fact]
    public async Task Given_IndexerThrowsOperationCanceledInTheLoop_When_AppIsNotStopping_Then_TheExceptionEndsTheService()
    {
        // The first pass (at start) fails with an ordinary error and is only logged; the pass after the signal
        // gets the OperationCanceledException inside the loop.
        var passes = 0;
        var services = new ServiceCollection();
        services.AddSingleton<ITextEmbedder>(new StubEmbedder());
        services.AddScoped<ListingIndexer>(_ => ++passes == 1
            ? throw new InvalidOperationException("first pass")
            : throw new OperationCanceledException("timeout"));
        await using var provider = services.BuildServiceProvider();
        var signal = new ListingIndexSignal();
        signal.Notify();
        using var service = new ListingIndexService(
            provider, provider.GetRequiredService<IServiceScopeFactory>(), signal, new NoOutputCache(),
            Options.Create(new SemanticSearchOptions()), new ConcurrentFakeLogger<ListingIndexService>());

        await service.StartAsync(CancellationToken.None);

        await AssertEndsCancelledWithoutStopAsync(service);
        passes.Should().Be(2);
    }

    [Fact]
    public async Task Given_TranslationHandlerThrowsOperationCanceled_When_AppIsNotStopping_Then_TheExceptionEndsTheService()
    {
        var services = new ServiceCollection();
        services.AddScoped<IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse>, CancelledTranslationHandler>();
        await using var provider = services.BuildServiceProvider();
        var queue = new TranslationQueue(Options.Create(new TranslationOptions()));
        queue.Enqueue(Guid.NewGuid());
        using var service = new TranslationService(
            provider.GetRequiredService<IServiceScopeFactory>(), queue, new ConcurrentFakeLogger<TranslationService>());

        await service.StartAsync(CancellationToken.None);

        await AssertEndsCancelledWithoutStopAsync(service);
    }

    // StopAsync is never called, so the stopping token is not cancelled.
    private static async Task AssertEndsCancelledWithoutStopAsync(Microsoft.Extensions.Hosting.BackgroundService service)
    {
        (await TranslationTestHost.WaitUntilAsync(() => service.ExecuteTask!.IsCompleted)).Should().BeTrue();
        service.ExecuteTask!.IsCanceled.Should().BeTrue();
        await FluentActions.Awaiting(() => service.ExecuteTask!).Should().ThrowAsync<OperationCanceledException>();
    }

    // The queue (or signal) is closed while the app is not stopping: the item already in it is handled, then
    // the wait ends with no next item, the loop ends and the service completes normally.

    [Fact]
    public async Task Given_ImageGenerationQueueClosed_When_AppIsNotStopping_Then_TheLoopEndsNormally()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IListingRepository>(new FakeListingRepository());
        services.AddSingleton<IReportRepository>(new FakeReportRepository());
        var handler = new SkippingImageHandler();
        services.AddSingleton<ICommandHandler<GenerateListingImageCommand, PhotoResponse>>(handler);
        await using var provider = services.BuildServiceProvider();
        var queue = new ImageGenerationQueue(Options.Create(new ImageGenerationOptions { Enabled = true }));
        queue.Enqueue(Guid.NewGuid());
        queue.Complete();
        using var service = new ImageGenerationService(
            provider.GetRequiredService<IServiceScopeFactory>(), queue, new ConcurrentFakeLogger<ImageGenerationService>());

        await service.StartAsync(CancellationToken.None);

        await AssertEndsNormallyWithoutStopAsync(service);
        handler.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Given_ListingIndexSignalClosed_When_AppIsNotStopping_Then_TheLoopEndsNormally()
    {
        // No ListingIndexer is registered: every pass fails and is only logged (at start, then after the signal).
        var services = new ServiceCollection();
        services.AddSingleton<ITextEmbedder>(new StubEmbedder());
        await using var provider = services.BuildServiceProvider();
        var signal = new ListingIndexSignal();
        signal.Notify();
        signal.Complete();
        var logger = new ConcurrentFakeLogger<ListingIndexService>();
        using var service = new ListingIndexService(
            provider, provider.GetRequiredService<IServiceScopeFactory>(), signal, new NoOutputCache(),
            Options.Create(new SemanticSearchOptions()), logger);

        await service.StartAsync(CancellationToken.None);

        await AssertEndsNormallyWithoutStopAsync(service);
        logger.Entries.Count(e => e.Level == LogLevel.Error).Should().Be(2);
    }

    [Fact]
    public async Task Given_TranslationQueueClosed_When_AppIsNotStopping_Then_TheLoopEndsNormally()
    {
        await using var provider = new ServiceCollection().BuildServiceProvider();
        var queue = new TranslationQueue(Options.Create(new TranslationOptions()));
        queue.Complete();
        using var service = new TranslationService(
            provider.GetRequiredService<IServiceScopeFactory>(), queue, new ConcurrentFakeLogger<TranslationService>());

        await service.StartAsync(CancellationToken.None);

        await AssertEndsNormallyWithoutStopAsync(service);
    }

    // StopAsync is never called, so the stopping token is not cancelled.
    private static async Task AssertEndsNormallyWithoutStopAsync(Microsoft.Extensions.Hosting.BackgroundService service)
    {
        (await TranslationTestHost.WaitUntilAsync(() => service.ExecuteTask!.IsCompleted)).Should().BeTrue();
        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    // Answers every listing with "nothing to do", as when the listing already has a photo.
    private sealed class SkippingImageHandler : ICommandHandler<GenerateListingImageCommand, PhotoResponse>
    {
        public int Calls { get; private set; }

        public Task<Result<PhotoResponse>> HandleAsync(GenerateListingImageCommand command, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(Result<PhotoResponse>.Failure(Error.Conflict("Photo.ListingHasPhotos", "The listing already has a photo.")));
        }
    }

    private sealed class CancelledImageHandler : ICommandHandler<GenerateListingImageCommand, PhotoResponse>
    {
        public Task<Result<PhotoResponse>> HandleAsync(GenerateListingImageCommand command, CancellationToken ct) =>
            throw new OperationCanceledException("timeout");
    }

    private sealed class CancelledTranslationHandler : IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse>
    {
        public Task<Result<GetListingTranslationResponse>> HandleAsync(GetListingTranslationQuery query, CancellationToken ct) =>
            throw new OperationCanceledException("timeout");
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
