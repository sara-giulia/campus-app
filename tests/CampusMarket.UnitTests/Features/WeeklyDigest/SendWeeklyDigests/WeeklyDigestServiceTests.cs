using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.WeeklyDigest.SendWeeklyDigests;

// One run of WeeklyDigestService (the one at start): the handler's answer decides the log.
// The loop itself is tested in PeriodicExpiryServiceTests.
public sealed class WeeklyDigestServiceTests
{
    private const string Started = "WeeklyDigestService started; running every 01:00:00.";

    private readonly FakeSendWeeklyDigestsHandler _handler = new();
    private readonly ConcurrentFakeLogger<WeeklyDigestService> _logger = new();
    private readonly TickingTimeProvider _time = new();

    private async Task RunOnceAsync(TimeSpan? interval = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICommandHandler<SendWeeklyDigestsCommand, int>>(_handler);
        await using var provider = services.BuildServiceProvider();
        var options = Options.Create(new WeeklyDigestOptions { Interval = interval ?? TimeSpan.FromHours(1) });
        using var service = new WeeklyDigestService(provider.GetRequiredService<IServiceScopeFactory>(), options, _time, _logger);

        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => _handler.Calls == 1)).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Given_DigestsSent_When_Running_Then_LogsTheCount()
    {
        _handler.Result = 2;

        await RunOnceAsync();

        _logger.Entries.Should().Equal(
            (LogLevel.Information, Started),
            (LogLevel.Information, "WeeklyDigestService sent 2 digest email(s)."));
    }

    [Fact]
    public async Task Given_NothingSent_When_Running_Then_OnlyTheStartIsLogged()
    {
        _handler.Result = 0;

        await RunOnceAsync();

        _logger.Entries.Should().Equal((LogLevel.Information, Started));
    }

    [Fact]
    public async Task Given_HandlerFails_When_Running_Then_LogsTheError()
    {
        _handler.Result = Result<int>.Failure(Error.Validation("Digest.Broken", "Something went wrong."));

        await RunOnceAsync();

        _logger.Entries.Should().Equal(
            (LogLevel.Information, Started),
            (LogLevel.Error, "WeeklyDigestService run failed: Digest.Broken Something went wrong."));
    }

    [Fact]
    public async Task Given_ConfiguredInterval_When_Running_Then_TheTimerUsesIt()
    {
        await RunOnceAsync(TimeSpan.FromMinutes(10));

        _time.Periods.Should().Equal(TimeSpan.FromMinutes(10));
        _logger.Entries.Should().Contain((LogLevel.Information, "WeeklyDigestService started; running every 00:10:00."));
    }

    [Fact]
    public void Given_NewOptions_When_Reading_Then_EnabledEveryHourInTheWeeklyDigestSection()
    {
        var options = new WeeklyDigestOptions();

        WeeklyDigestOptions.SectionName.Should().Be("WeeklyDigest");
        options.Enabled.Should().BeTrue();
        options.Interval.Should().Be(TimeSpan.FromHours(1));
    }

    private sealed class FakeSendWeeklyDigestsHandler : ICommandHandler<SendWeeklyDigestsCommand, int>
    {
        private int _calls;

        public Result<int> Result { get; set; } = 0;

        public int Calls => Volatile.Read(ref _calls);

        public Task<Result<int>> HandleAsync(SendWeeklyDigestsCommand command, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            return Task.FromResult(Result);
        }
    }
}
