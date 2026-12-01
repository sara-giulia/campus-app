namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// Ml:Retraining:Executor = InProcess (local, Development, integration tests): trains the queued runs one at a time
// in this API process. The CPU work runs on its own low-priority thread with its own MLContext (TrainingThread,
// ModelRetrainer). At start, a run left Queued or Running by a previous process (stopped or crashed in the
// middle) becomes Interrupted: it is never resumed, the Admin starts a new one.
public sealed partial class InProcessRetrainingService(
    RetrainingQueue queue,
    RetrainingRunner runner,
    ILogger<InProcessRetrainingService> logger)
    : BackgroundService
{
    public const string RestartedMessage = "The API restarted before the run finished.";

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await runner.InterruptOpenRunAsync(RestartedMessage, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The API must still start; the open run then waits for the watchdog.
            LogStartupFailed(logger, ex);
        }

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // The queue never ends: the loop is left only by the cancellation below.
            while (true)
            {
                var runId = await queue.ReadAsync(stoppingToken);
                try
                {
                    await runner.RunAsync(runId, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The runner records the outcome itself; this only happens when the database is unreachable.
                    LogRunFailed(logger, ex, runId);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not mark the open retraining run as interrupted at startup.")]
    private static partial void LogStartupFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Retraining run {RunId} could not be recorded.")]
    private static partial void LogRunFailed(ILogger logger, Exception exception, Guid runId);
}
