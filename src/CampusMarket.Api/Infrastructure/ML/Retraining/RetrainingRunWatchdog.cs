using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Infrastructure.Background;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// Once a minute: a run still Queued after Ml:Retraining:QueuedTimeoutMinutes becomes Failed (the worker never
// picked it up: the workflow was not started, or the in-process queue was lost). With GitHubActions also a run
// Running for longer than RunningTimeoutMinutes (the workflow died without reporting). Registered only when
// retraining is enabled.
public sealed class RetrainingRunWatchdog(
    IServiceScopeFactory scopeFactory,
    RetrainingRunner runner,
    IOptions<RetrainingOptions> options,
    TimeProvider timeProvider,
    ILogger<RetrainingRunWatchdog> logger)
    : PeriodicExpiryService(scopeFactory, timeProvider, logger)
{
    protected override string ServiceName => "Retraining run watchdog";

    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken ct) =>
        await runner.FailStaleRunAsync(
            checkRunning: options.Value.Executor == RetrainingExecutorKind.GitHubActions, ct);
}
