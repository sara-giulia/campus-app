using CampusMarket.Api.Common.Background;
using CampusMarket.Api.Common.CQRS;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

// Runs SendWeeklyDigests periodically: every member who opted in gets their digest once their week is over.
public sealed partial class WeeklyDigestService(
    IServiceScopeFactory scopeFactory,
    IOptions<WeeklyDigestOptions> options,
    TimeProvider timeProvider,
    ILogger<WeeklyDigestService> logger)
    : PeriodicExpiryService(scopeFactory, timeProvider, logger)
{
    protected override string ServiceName => nameof(WeeklyDigestService);

    protected override TimeSpan Interval => options.Value.Interval;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken ct)
    {
        var handler = services.GetRequiredService<ICommandHandler<SendWeeklyDigestsCommand, int>>();

        var result = await handler.HandleAsync(new SendWeeklyDigestsCommand(), ct);

        if (result.IsFailure)
        {
            LogRunFailed(Logger, ServiceName, result.Error.Code, result.Error.Message);
            return;
        }

        if (result.Value > 0)
            LogSent(Logger, result.Value);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "WeeklyDigestService sent {Count} digest email(s).")]
    private static partial void LogSent(ILogger logger, int count);
}
