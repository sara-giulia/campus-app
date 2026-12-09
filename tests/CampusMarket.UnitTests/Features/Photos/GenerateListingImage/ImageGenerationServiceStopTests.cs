using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Features.Photos;
using CampusMarket.Api.Features.Photos.GenerateListingImage;
using CampusMarket.Api.Infrastructure.Images;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Photos.GenerateListingImage;

// The loop waits on its queue with the stopping token: stopping the app cancels that wait, and the service
// must still end normally (not as a cancelled task).
public sealed class ImageGenerationServiceStopTests
{
    // The start pass reads the listings and the reports, so both fakes are always registered.
    private static ServiceCollection BaseServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IListingRepository>(new FakeListingRepository());
        services.AddSingleton<IReportRepository>(new FakeReportRepository());
        return services;
    }

    private static ImageGenerationQueue EnabledQueue() =>
        new(Options.Create(new ImageGenerationOptions { Enabled = true }));

    private static ImageGenerationService BuildService(ServiceProvider provider, ImageGenerationQueue queue) =>
        new(provider.GetRequiredService<IServiceScopeFactory>(), queue, new ConcurrentFakeLogger<ImageGenerationService>());

    [Fact]
    public async Task Given_ImageGenerationServiceWaitingOnAnEmptyQueue_When_Stopping_Then_TheServiceEndsNormally()
    {
        await using var provider = BaseServices().BuildServiceProvider();
        using var service = BuildService(provider, EnabledQueue());
        await service.StartAsync(CancellationToken.None);

        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    // An OperationCanceledException that does not come from the stopping token (an HTTP timeout in a handler,
    // say) is not a stop: the catch filter lets it through and the service ends as a cancelled task.
    [Fact]
    public async Task Given_ImageHandlerThrowsOperationCanceled_When_AppIsNotStopping_Then_TheExceptionEndsTheService()
    {
        var services = BaseServices();
        services.AddScoped<ICommandHandler<GenerateListingImageCommand, PhotoResponse>, CancelledImageHandler>();
        await using var provider = services.BuildServiceProvider();
        var queue = EnabledQueue();
        queue.Enqueue(Guid.NewGuid());
        using var service = BuildService(provider, queue);

        await service.StartAsync(CancellationToken.None);

        await BackgroundServiceAssert.EndsCancelledWithoutStopAsync(service);
    }

    // The queue is closed while the app is not stopping: the item already in it is handled, then the wait
    // ends with no next item, the loop ends and the service completes normally.
    [Fact]
    public async Task Given_ImageGenerationQueueClosed_When_AppIsNotStopping_Then_TheLoopEndsNormally()
    {
        var services = BaseServices();
        var handler = new SkippingImageHandler();
        services.AddSingleton<ICommandHandler<GenerateListingImageCommand, PhotoResponse>>(handler);
        await using var provider = services.BuildServiceProvider();
        var queue = EnabledQueue();
        queue.Enqueue(Guid.NewGuid());
        queue.Complete();
        using var service = BuildService(provider, queue);

        await service.StartAsync(CancellationToken.None);

        await BackgroundServiceAssert.EndsNormallyWithoutStopAsync(service);
        handler.Calls.Should().Be(1);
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
}
