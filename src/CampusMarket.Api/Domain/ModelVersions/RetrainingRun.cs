using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.ModelVersions;

// Stored by name (string).
public enum RetrainingRunStatus
{
    Queued,
    Running,
    Succeeded,
    Failed,
    Interrupted
}

// The step a Running run is on. Stored by name (string).
public enum RetrainingStage
{
    Loading,
    TrainingCategory,
    EvaluatingCategory,
    TrainingSpam,
    EvaluatingSpam,
    Saving
}

// One retraining of the Category and Spam models, asked for by an Admin and run in the background.
// At most one run is Queued or Running at a time (partial unique index in the database).
// Queued -> Running -> Succeeded | Failed; Queued or Running -> Interrupted (API stopped or restarted).
// Succeeded means the run worked, even when the quality gate rejected the new versions.
public sealed class RetrainingRun
{
    public const int MaxErrorLength = 2000;
    public const int MaxProgress = 100;

    // The partial unique index that allows at most one Queued or Running run (created in AddModelVersions).
    public const string OneOpenIndexName = "IX_RetrainingRuns_OneOpen";

    public Guid Id { get; private set; }
    public Guid RequestedBy { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }
    public RetrainingRunStatus Status { get; private set; }
    public RetrainingStage? Stage { get; private set; }
    public int Progress { get; private set; }
    public string? Error { get; private set; }
    // JSON with how many feedback examples the run used, per model and label.
    public string? ExampleCounts { get; private set; }

    private RetrainingRun() { }

    public static Result<RetrainingRun> Queue(Guid requestedBy, DateTimeOffset requestedAt)
    {
        if (requestedBy == Guid.Empty)
            return Result<RetrainingRun>.Failure(Common.Error.Validation(
                "RetrainingRun.RequestedByEmpty", "Requested by must not be empty."));

        return new RetrainingRun
        {
            Id = Guid.NewGuid(),
            RequestedBy = requestedBy,
            RequestedAt = requestedAt.ToUniversalTime(),
            Status = RetrainingRunStatus.Queued
        };
    }

    public bool IsOpen => Status is RetrainingRunStatus.Queued or RetrainingRunStatus.Running;

    public Result<RetrainingRun> Start(DateTimeOffset startedAt, string? exampleCounts = null)
    {
        if (Status != RetrainingRunStatus.Queued)
            return InvalidTransition(RetrainingRunStatus.Running);

        Status = RetrainingRunStatus.Running;
        StartedAt = startedAt.ToUniversalTime();
        Stage = RetrainingStage.Loading;
        Progress = 0;
        ExampleCounts = exampleCounts;
        return this;
    }

    public Result<RetrainingRun> ReportProgress(RetrainingStage stage, int progress)
    {
        if (Status != RetrainingRunStatus.Running)
            return Result<RetrainingRun>.Failure(Common.Error.Conflict(
                "RetrainingRun.NotRunning", "Progress can only be reported while the run is running."));
        if (!Enum.IsDefined(stage))
            return Result<RetrainingRun>.Failure(Common.Error.Validation(
                "RetrainingRun.StageInvalid", "The stage is not valid."));

        Stage = stage;
        // Progress never goes back and stays within 0-100.
        Progress = Math.Max(Progress, Math.Clamp(progress, 0, MaxProgress));
        return this;
    }

    public Result<RetrainingRun> Complete(DateTimeOffset finishedAt)
    {
        if (Status != RetrainingRunStatus.Running)
            return InvalidTransition(RetrainingRunStatus.Succeeded);

        Status = RetrainingRunStatus.Succeeded;
        Progress = MaxProgress;
        FinishedAt = finishedAt.ToUniversalTime();
        return this;
    }

    public Result<RetrainingRun> Fail(string error, DateTimeOffset finishedAt)
    {
        if (Status != RetrainingRunStatus.Running)
            return InvalidTransition(RetrainingRunStatus.Failed);

        Status = RetrainingRunStatus.Failed;
        Error = Shorten(error);
        FinishedAt = finishedAt.ToUniversalTime();
        return this;
    }

    /// <summary>
    /// Queued -> Failed: the run never started (the worker could not be dispatched, or it did not pick the run
    /// up in time). A Running run fails through <see cref="Fail"/>.
    /// </summary>
    public Result<RetrainingRun> FailBeforeStart(string error, DateTimeOffset finishedAt)
    {
        if (Status != RetrainingRunStatus.Queued)
            return InvalidTransition(RetrainingRunStatus.Failed);

        Status = RetrainingRunStatus.Failed;
        Error = Shorten(error);
        FinishedAt = finishedAt.ToUniversalTime();
        return this;
    }

    public static string QueuedTooLongMessage(TimeSpan timeout) => string.Create(
        System.Globalization.CultureInfo.InvariantCulture,
        $"The run did not start within {timeout.TotalMinutes:0} minutes: the retraining worker never picked it up.");

    public static string RunningTooLongMessage(TimeSpan timeout) => string.Create(
        System.Globalization.CultureInfo.InvariantCulture,
        $"The run did not finish within {timeout.TotalMinutes:0} minutes: the retraining worker stopped without reporting.");

    /// <summary>True when the run is still Queued more than <paramref name="timeout"/> after it was asked for.</summary>
    public bool IsQueuedLongerThan(TimeSpan timeout, DateTimeOffset now) =>
        Status == RetrainingRunStatus.Queued && now - RequestedAt > timeout;

    /// <summary>True when the run is still Running more than <paramref name="timeout"/> after it started.</summary>
    public bool IsRunningLongerThan(TimeSpan timeout, DateTimeOffset now) =>
        Status == RetrainingRunStatus.Running && StartedAt is { } started && now - started > timeout;

    public Result<RetrainingRun> Interrupt(string reason, DateTimeOffset finishedAt)
    {
        if (!IsOpen)
            return InvalidTransition(RetrainingRunStatus.Interrupted);

        Status = RetrainingRunStatus.Interrupted;
        Error = Shorten(reason);
        FinishedAt = finishedAt.ToUniversalTime();
        return this;
    }

    private Result<RetrainingRun> InvalidTransition(RetrainingRunStatus to) =>
        Result<RetrainingRun>.Failure(Common.Error.Conflict(
            "RetrainingRun.InvalidTransition", $"A {Status} run cannot become {to}."));

    private static string? Shorten(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var trimmed = text.Trim();
        // Stryker disable once Equality : at exactly MaxErrorLength, trimmed[..MaxErrorLength] is the same string
        return trimmed.Length <= MaxErrorLength ? trimmed : trimmed[..MaxErrorLength];
    }
}
