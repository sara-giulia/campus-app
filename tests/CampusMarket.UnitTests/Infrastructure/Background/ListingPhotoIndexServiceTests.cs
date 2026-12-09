using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CampusMarket.UnitTests.Infrastructure.Background;

public sealed class ListingPhotoIndexServiceTests
{
    private readonly ConcurrentFakeLogger<ListingPhotoIndexService> _logger = new();

    private static bool HasMessage(ConcurrentFakeLogger<ListingPhotoIndexService> logger, LogLevel level, string text) =>
        logger.Entries.Any(e => e.Level == level && e.Message.Contains(text, StringComparison.Ordinal));

    [Fact]
    public async Task Given_NoImageEmbedderRegistered_When_Starting_Then_LogsOffAndStopsImmediately()
    {
        await using var provider = new ServiceCollection().BuildServiceProvider();
        using var service = new ListingPhotoIndexService(provider, provider.GetRequiredService<IServiceScopeFactory>(), _logger);

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
        HasMessage(_logger, LogLevel.Information, "Search by photo is off").Should().BeTrue();
    }

    [Fact]
    public async Task Given_NoImageEmbedderImplementation_When_Starting_Then_LogsOffAndStopsImmediately()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IImageEmbedder, NoImageEmbedder>();
        await using var provider = services.BuildServiceProvider();
        using var service = new ListingPhotoIndexService(provider, provider.GetRequiredService<IServiceScopeFactory>(), _logger);

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
        HasMessage(_logger, LogLevel.Information, "Search by photo is off").Should().BeTrue();
    }

    [Fact]
    public async Task Given_IndexerThrowsOnFirstPass_When_Starting_Then_LogsFailedAndKeepsLooping()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IImageEmbedder>(new FakeImageEmbedder());
        services.AddScoped<ListingPhotoIndexer>(_ => throw new InvalidOperationException("db down"));
        await using var provider = services.BuildServiceProvider();
        using var service = new ListingPhotoIndexService(provider, provider.GetRequiredService<IServiceScopeFactory>(), _logger);

        await service.StartAsync(CancellationToken.None);
        (await WaitUntilAsync(() => _logger.Entries.Any(e => e.Level == LogLevel.Error))).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);

        HasMessage(_logger, LogLevel.Error, "Indexing photos for the search by photo failed").Should().BeTrue();
        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task Given_IndexerThrowsOperationCancelledInLoop_When_Stopping_Then_EndsNormally()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IImageEmbedder>(new FakeImageEmbedder());
        services.AddScoped<ListingPhotoIndexer>(_ => throw new InvalidOperationException("still failing"));
        await using var provider = services.BuildServiceProvider();
        using var service = new ListingPhotoIndexService(provider, provider.GetRequiredService<IServiceScopeFactory>(), _logger);

        await service.StartAsync(CancellationToken.None);
        (await WaitUntilAsync(() => _logger.Entries.Any(e => e.Level == LogLevel.Error))).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
                return true;
            await Task.Delay(20);
        }
        return condition();
    }
}
