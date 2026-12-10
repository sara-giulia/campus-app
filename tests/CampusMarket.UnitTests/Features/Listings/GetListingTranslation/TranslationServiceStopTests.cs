using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Infrastructure.Translation;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Listings.GetListingTranslation;

// How TranslationService ends when the app is not stopping. The normal stop (StopAsync while it waits on
// the queue) is checked in TranslationServiceTests.
public sealed class TranslationServiceStopTests
{
    // An OperationCanceledException that does not come from the stopping token (an HTTP timeout in a handler,
    // say) is not a stop: the catch filter lets it through and the service ends as a cancelled task.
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

        await BackgroundServiceAssert.EndsCancelledWithoutStopAsync(service);
    }

    // The queue is closed while the app is not stopping: the wait ends with no next item, the loop ends and
    // the service completes normally.
    [Fact]
    public async Task Given_TranslationQueueClosed_When_AppIsNotStopping_Then_TheLoopEndsNormally()
    {
        await using var provider = new ServiceCollection().BuildServiceProvider();
        var queue = new TranslationQueue(Options.Create(new TranslationOptions()));
        queue.Complete();
        using var service = new TranslationService(
            provider.GetRequiredService<IServiceScopeFactory>(), queue, new ConcurrentFakeLogger<TranslationService>());

        await service.StartAsync(CancellationToken.None);

        await BackgroundServiceAssert.EndsNormallyWithoutStopAsync(service);
    }

    private sealed class CancelledTranslationHandler : IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse>
    {
        public Task<Result<GetListingTranslationResponse>> HandleAsync(GetListingTranslationQuery query, CancellationToken ct) =>
            throw new OperationCanceledException("timeout");
    }
}
