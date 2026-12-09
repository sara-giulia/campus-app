using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Background;

// Runs CheckSavedSearches periodically: the members are told about the new listings that match their saved searches.
public sealed partial class SavedSearchAlertService(
    IServiceScopeFactory scopeFactory,
    IOptions<SavedSearchAlertOptions> options,
    TimeProvider timeProvider,
    ILogger<SavedSearchAlertService> logger)
    : PeriodicExpiryService(scopeFactory, timeProvider, logger)
{
    protected override string ServiceName => nameof(SavedSearchAlertService);

    protected override TimeSpan Interval => options.Value.Interval;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken ct)
    {
        var handler = services.GetRequiredService<ICommandHandler<CheckSavedSearchesCommand, int>>();

        var result = await handler.HandleAsync(new CheckSavedSearchesCommand(), ct);

        if (result.IsFailure)
        {
            LogRunFailed(Logger, ServiceName, result.Error.Code, result.Error.Message);
            return;
        }

        if (result.Value > 0)
            LogNotified(Logger, result.Value);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SavedSearchAlertService sent {Count} notification(s).")]
    private static partial void LogNotified(ILogger logger, int count);
}
