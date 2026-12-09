using System.Collections.Concurrent;
using CampusMarket.Api.Common.Background;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CampusMarket.UnitTests.Common.Background;

// The loop shared by the expiry services, through a small subclass: one run at start, one per tick of the
// TimeProvider's timer, a failed run only logged, and a stop that ends the task normally.
public sealed class PeriodicExpiryServiceTests
{
    private const string StartedMessage = "TestExpiryService started; running every 00:05:00.";

    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    private readonly TickingTimeProvider _time = new();
    private readonly ConcurrentFakeLogger<TestExpiryService> _logger = new();

    private TestExpiryService BuildService(ServiceProvider provider, Func<int, CancellationToken, Task> run) =>
        new(provider.GetRequiredService<IServiceScopeFactory>(), _time, _logger, run);

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopeMarker>();
        return services.BuildServiceProvider();
    }

    private static readonly Func<int, CancellationToken, Task> Succeeds = (_, _) => Task.CompletedTask;

    private List<LogLevel> ErrorAndAbove() =>
        _logger.Entries.Where(e => e.Level >= LogLevel.Error).Select(e => e.Level).ToList();

    [Fact]
    public async Task Given_Started_When_NoTickYet_Then_RunsOnceAndLogsTheInterval()
    {
        await using var provider = BuildProvider();
        using var service = BuildService(provider, Succeeds);

        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 1)).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);

        service.Runs.Should().Be(1);
        _logger.Entries.Should().Equal((LogLevel.Information, StartedMessage));
        _time.Periods.Should().Equal(Interval);
    }

    [Fact]
    public async Task Given_Running_When_TheTimerTicks_Then_RunsAgainInANewScope()
    {
        await using var provider = BuildProvider();
        using var service = BuildService(provider, Succeeds);
        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 1)).Should().BeTrue();

        _time.Tick();
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 2)).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);

        service.Scopes.Distinct().Should().HaveCount(2);
        ErrorAndAbove().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ARunThatThrows_When_TheTimerTicks_Then_TheErrorIsLoggedAndTheNextRunHappens()
    {
        await using var provider = BuildProvider();
        using var service = BuildService(provider, (run, _) =>
            run == 1 ? throw new InvalidOperationException("db down") : Task.CompletedTask);
        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 1)).Should().BeTrue();

        _time.Tick();
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 2)).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);

        _logger.Entries.Should().Equal(
            (LogLevel.Information, StartedMessage),
            (LogLevel.Error, "TestExpiryService run failed."));
        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task Given_ARunCancelledWhileTheAppIsNotStopping_When_TheTimerTicks_Then_ItIsLoggedAsAFailureAndTheLoopGoesOn()
    {
        await using var provider = BuildProvider();
        using var service = BuildService(provider, (run, _) =>
            run == 1 ? throw new OperationCanceledException("timeout") : Task.CompletedTask);
        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 1)).Should().BeTrue();

        _time.Tick();
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 2)).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);

        _logger.Entries.Count(e => e.Level == LogLevel.Error && e.Message == "TestExpiryService run failed.").Should().Be(1);
        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task Given_WaitingForTheNextTick_When_Stopping_Then_TheServiceEndsNormallyWithoutAnotherRun()
    {
        await using var provider = BuildProvider();
        using var service = BuildService(provider, Succeeds);
        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 1)).Should().BeTrue();

        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
        service.Runs.Should().Be(1);
        ErrorAndAbove().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ARunInProgress_When_Stopping_Then_TheRunIsCancelledAndTheServiceEndsNormally()
    {
        await using var provider = BuildProvider();
        using var service = BuildService(provider, (_, ct) => Task.Delay(Timeout.Infinite, ct));
        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 1)).Should().BeTrue();

        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
        ErrorAndAbove().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ARunThatReportsAFailedResult_When_Running_Then_TheCodeAndMessageAreLogged()
    {
        await using var provider = BuildProvider();
        using var service = BuildService(provider, (_, _) =>
        {
            TestExpiryService.ReportFailure(_logger, "Listing.Broken", "Something went wrong.");
            return Task.CompletedTask;
        });
        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => service.Runs == 1)).Should().BeTrue();

        await service.StopAsync(CancellationToken.None);

        _logger.Entries.Should().Contain((LogLevel.Error, "TestExpiryService run failed: Listing.Broken Something went wrong."));
    }

    private sealed class ScopeMarker;

    private sealed class TestExpiryService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger logger,
        Func<int, CancellationToken, Task> run)
        : PeriodicExpiryService(scopeFactory, timeProvider, logger)
    {
        private int _runs;
        private readonly ConcurrentQueue<object> _scopes = new();

        public int Runs => Volatile.Read(ref _runs);

        public IReadOnlyList<object> Scopes => _scopes.ToArray();

        protected override string ServiceName => nameof(TestExpiryService);

        protected override TimeSpan Interval => PeriodicExpiryServiceTests.Interval;

        protected override Task RunOnceAsync(IServiceProvider services, CancellationToken ct)
        {
            _scopes.Enqueue(services.GetRequiredService<ScopeMarker>());
            var number = Interlocked.Increment(ref _runs);
            return run(number, ct);
        }

        public static void ReportFailure(ILogger logger, string code, string message) =>
            LogRunFailed(logger, nameof(TestExpiryService), code, message);
    }
}
