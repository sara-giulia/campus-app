using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.Listings.ExpireReservations;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Listings.ExpireReservations;

// One run of ReservationExpiryService (the one at start): the handler's answer decides the log. The loop
// itself is tested in PeriodicExpiryServiceTests.
public sealed class ReservationExpiryServiceTests
{
    private const string StartedMessage = "ReservationExpiryService started; running every 00:05:00.";

    private readonly FakeExpireReservationsHandler _handler = new();
    private readonly ConcurrentFakeLogger<ReservationExpiryService> _logger = new();
    private readonly TickingTimeProvider _time = new();

    private async Task RunOnceAsync()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICommandHandler<ExpireReservationsCommand, int>>(_handler);
        await using var provider = services.BuildServiceProvider();
        var options = Options.Create(new ReservationExpiryOptions());
        using var service = new ReservationExpiryService(provider.GetRequiredService<IServiceScopeFactory>(), options, _time, _logger);

        await service.StartAsync(CancellationToken.None);
        (await BackgroundServiceAssert.WaitUntilAsync(() => _handler.Calls == 1)).Should().BeTrue();
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Given_ReservationsExpired_When_Running_Then_LogsTheCount()
    {
        _handler.Result = 3;

        await RunOnceAsync();

        _logger.Entries.Should().Equal(
            (LogLevel.Information, StartedMessage),
            (LogLevel.Information, "ReservationExpiryService expired 3 reservation(s)."));
    }

    [Fact]
    public async Task Given_NothingExpired_When_Running_Then_OnlyTheStartIsLogged()
    {
        _handler.Result = 0;

        await RunOnceAsync();

        _logger.Entries.Should().Equal((LogLevel.Information, StartedMessage));
    }

    [Fact]
    public async Task Given_HandlerFails_When_Running_Then_LogsTheError()
    {
        _handler.Result = Result<int>.Failure(Error.Validation("Reservation.Broken", "Something went wrong."));

        await RunOnceAsync();

        _logger.Entries.Should().Equal(
            (LogLevel.Information, StartedMessage),
            (LogLevel.Error, "ReservationExpiryService run failed: Reservation.Broken Something went wrong."));
    }

    [Fact]
    public async Task Given_DefaultOptions_When_Running_Then_TheTimerTicksEveryFiveMinutes()
    {
        await RunOnceAsync();

        _time.Periods.Should().Equal(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void Given_NewOptions_When_Reading_Then_EnabledInTheReservationExpirySection()
    {
        var options = new ReservationExpiryOptions();

        ReservationExpiryOptions.SectionName.Should().Be("ReservationExpiry");
        options.Enabled.Should().BeTrue();
        options.Interval.Should().Be(TimeSpan.FromMinutes(5));
    }

    private sealed class FakeExpireReservationsHandler : ICommandHandler<ExpireReservationsCommand, int>
    {
        private int _calls;

        public Result<int> Result { get; set; } = 0;

        public int Calls => Volatile.Read(ref _calls);

        public Task<Result<int>> HandleAsync(ExpireReservationsCommand command, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            return Task.FromResult(Result);
        }
    }
}
