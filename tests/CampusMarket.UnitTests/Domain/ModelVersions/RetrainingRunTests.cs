using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Domain.ModelVersions;

public class RetrainingRunTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset StartedAt = Now.AddMinutes(1);
    private static readonly DateTimeOffset EndedAt = Now.AddMinutes(5);
    private static readonly DateTimeOffset Later = Now.AddMinutes(30);
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private const string ExampleCounts = "{\"spam\":{\"spam\":3,\"not spam\":5}}";

    private static RetrainingRun RunIn(RetrainingRunStatus status)
    {
        var run = RetrainingRun.Queue(AdminId, Now).Value;
        return status switch
        {
            RetrainingRunStatus.Queued => run,
            RetrainingRunStatus.Running => run.Start(StartedAt).Value,
            RetrainingRunStatus.Succeeded => run.Start(StartedAt).Value.Complete(EndedAt).Value,
            RetrainingRunStatus.Failed => run.Start(StartedAt).Value.Fail("Out of memory", EndedAt).Value,
            RetrainingRunStatus.Interrupted => run.Interrupt("API stopped", EndedAt).Value,
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
    }

    private static Error InvalidTransition(RetrainingRunStatus from, RetrainingRunStatus to) =>
        new("RetrainingRun.InvalidTransition", $"A {from} run cannot become {to}.", ErrorType.Conflict);

    [Fact]
    public void Given_Admin_When_Queueing_Then_ReturnsQueuedRunWithEveryField()
    {
        var requestedAt = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(2));

        var result = RetrainingRun.Queue(AdminId, requestedAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.RequestedBy.Should().Be(AdminId);
        result.Value.RequestedAt.Should().Be(Now);
        result.Value.RequestedAt.Offset.Should().Be(TimeSpan.Zero);
        result.Value.Status.Should().Be(RetrainingRunStatus.Queued);
        result.Value.StartedAt.Should().BeNull();
        result.Value.FinishedAt.Should().BeNull();
        result.Value.Stage.Should().BeNull();
        result.Value.Progress.Should().Be(0);
        result.Value.Error.Should().BeNull();
        result.Value.ExampleCounts.Should().BeNull();
    }

    [Fact]
    public void Given_AdminTwice_When_Queueing_Then_ReturnsTwoDifferentIds()
    {
        var first = RetrainingRun.Queue(AdminId, Now);
        var second = RetrainingRun.Queue(AdminId, Now);

        first.Value.Id.Should().NotBe(second.Value.Id);
    }

    [Fact]
    public void Given_EmptyAdmin_When_Queueing_Then_ReturnsRequestedByEmpty()
    {
        var result = RetrainingRun.Queue(Guid.Empty, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "RetrainingRun.RequestedByEmpty", "Requested by must not be empty.", ErrorType.Validation));
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Queued, true)]
    [InlineData(RetrainingRunStatus.Running, true)]
    [InlineData(RetrainingRunStatus.Succeeded, false)]
    [InlineData(RetrainingRunStatus.Failed, false)]
    [InlineData(RetrainingRunStatus.Interrupted, false)]
    public void Given_RunInStatus_When_CheckingIsOpen_Then_TrueOnlyForQueuedAndRunning(
        RetrainingRunStatus status, bool expected)
    {
        var run = RunIn(status);

        var isOpen = run.IsOpen;

        isOpen.Should().Be(expected);
    }

    [Fact]
    public void Given_QueuedRun_When_Starting_Then_IsRunningAtLoadingWithStartTimeAndExampleCounts()
    {
        var run = RunIn(RetrainingRunStatus.Queued);
        var startedAt = new DateTimeOffset(2026, 1, 1, 12, 1, 0, TimeSpan.FromHours(2));

        var result = run.Start(startedAt, ExampleCounts);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(run);
        run.Status.Should().Be(RetrainingRunStatus.Running);
        run.StartedAt.Should().Be(StartedAt);
        run.StartedAt!.Value.Offset.Should().Be(TimeSpan.Zero);
        run.Stage.Should().Be(RetrainingStage.Loading);
        run.Progress.Should().Be(0);
        run.ExampleCounts.Should().Be(ExampleCounts);
        run.FinishedAt.Should().BeNull();
    }

    [Fact]
    public void Given_QueuedRun_When_StartingWithoutExampleCounts_Then_ExampleCountsIsNull()
    {
        var run = RunIn(RetrainingRunStatus.Queued);

        var result = run.Start(StartedAt);

        result.IsSuccess.Should().BeTrue();
        run.ExampleCounts.Should().BeNull();
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Running)]
    [InlineData(RetrainingRunStatus.Succeeded)]
    [InlineData(RetrainingRunStatus.Failed)]
    [InlineData(RetrainingRunStatus.Interrupted)]
    public void Given_RunNotQueued_When_Starting_Then_ReturnsInvalidTransitionAndChangesNothing(RetrainingRunStatus status)
    {
        var run = RunIn(status);
        var startedAt = run.StartedAt;
        var stage = run.Stage;

        var result = run.Start(Later, ExampleCounts);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidTransition(status, RetrainingRunStatus.Running));
        run.Status.Should().Be(status);
        run.StartedAt.Should().Be(startedAt);
        run.Stage.Should().Be(stage);
        run.ExampleCounts.Should().BeNull();
    }

    [Fact]
    public void Given_RunningRun_When_ReportingProgress_Then_StageAndProgressAreSet()
    {
        var run = RunIn(RetrainingRunStatus.Running);

        var result = run.ReportProgress(RetrainingStage.TrainingSpam, 40);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(run);
        run.Stage.Should().Be(RetrainingStage.TrainingSpam);
        run.Progress.Should().Be(40);
    }

    [Fact]
    public void Given_ProgressAt30_When_ReportingHigherProgress_Then_ProgressIsTheHigherValue()
    {
        var run = RunIn(RetrainingRunStatus.Running);
        run.ReportProgress(RetrainingStage.TrainingCategory, 30);

        run.ReportProgress(RetrainingStage.EvaluatingCategory, 50);

        run.Progress.Should().Be(50);
        run.Stage.Should().Be(RetrainingStage.EvaluatingCategory);
    }

    [Fact]
    public void Given_ProgressAt50_When_ReportingLowerProgress_Then_ProgressNeverGoesBackButStageChanges()
    {
        var run = RunIn(RetrainingRunStatus.Running);
        run.ReportProgress(RetrainingStage.EvaluatingCategory, 50);

        run.ReportProgress(RetrainingStage.Saving, 30);

        run.Progress.Should().Be(50);
        run.Stage.Should().Be(RetrainingStage.Saving);
    }

    [Fact]
    public void Given_RunningRun_When_ReportingProgressAbove100_Then_ProgressIs100()
    {
        var run = RunIn(RetrainingRunStatus.Running);

        run.ReportProgress(RetrainingStage.Saving, 150);

        run.Progress.Should().Be(RetrainingRun.MaxProgress);
        run.Progress.Should().Be(100);
    }

    [Fact]
    public void Given_RunningRun_When_ReportingNegativeProgress_Then_ProgressStaysZero()
    {
        var run = RunIn(RetrainingRunStatus.Running);

        run.ReportProgress(RetrainingStage.Loading, -5);

        run.Progress.Should().Be(0);
    }

    [Fact]
    public void Given_RunningRun_When_ReportingUndefinedStage_Then_ReturnsStageInvalidAndChangesNothing()
    {
        var run = RunIn(RetrainingRunStatus.Running);
        run.ReportProgress(RetrainingStage.TrainingSpam, 40);

        var result = run.ReportProgress((RetrainingStage)99, 60);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("RetrainingRun.StageInvalid", "The stage is not valid.", ErrorType.Validation));
        run.Stage.Should().Be(RetrainingStage.TrainingSpam);
        run.Progress.Should().Be(40);
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Queued)]
    [InlineData(RetrainingRunStatus.Succeeded)]
    [InlineData(RetrainingRunStatus.Failed)]
    [InlineData(RetrainingRunStatus.Interrupted)]
    public void Given_RunNotRunning_When_ReportingProgress_Then_ReturnsNotRunningAndChangesNothing(RetrainingRunStatus status)
    {
        var run = RunIn(status);
        var stage = run.Stage;
        var progress = run.Progress;

        var result = run.ReportProgress(RetrainingStage.Saving, 60);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "RetrainingRun.NotRunning", "Progress can only be reported while the run is running.", ErrorType.Conflict));
        run.Status.Should().Be(status);
        run.Stage.Should().Be(stage);
        run.Progress.Should().Be(progress);
    }

    [Fact]
    public void Given_QueuedRunAndUndefinedStage_When_ReportingProgress_Then_ReturnsNotRunningFirst()
    {
        var run = RunIn(RetrainingRunStatus.Queued);

        var result = run.ReportProgress((RetrainingStage)99, 60);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("RetrainingRun.NotRunning");
    }

    [Fact]
    public void Given_RunningRun_When_Completing_Then_IsSucceededWithFullProgressAndFinishTime()
    {
        var run = RunIn(RetrainingRunStatus.Running);
        run.ReportProgress(RetrainingStage.Saving, 90);
        var finishedAt = new DateTimeOffset(2026, 1, 1, 12, 5, 0, TimeSpan.FromHours(2));

        var result = run.Complete(finishedAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(run);
        run.Status.Should().Be(RetrainingRunStatus.Succeeded);
        run.Progress.Should().Be(100);
        run.FinishedAt.Should().Be(EndedAt);
        run.FinishedAt!.Value.Offset.Should().Be(TimeSpan.Zero);
        run.Error.Should().BeNull();
        run.Stage.Should().Be(RetrainingStage.Saving);
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Queued)]
    [InlineData(RetrainingRunStatus.Succeeded)]
    [InlineData(RetrainingRunStatus.Failed)]
    [InlineData(RetrainingRunStatus.Interrupted)]
    public void Given_RunNotRunning_When_Completing_Then_ReturnsInvalidTransitionAndChangesNothing(RetrainingRunStatus status)
    {
        var run = RunIn(status);
        var finishedAt = run.FinishedAt;
        var progress = run.Progress;

        var result = run.Complete(Later);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidTransition(status, RetrainingRunStatus.Succeeded));
        run.Status.Should().Be(status);
        run.FinishedAt.Should().Be(finishedAt);
        run.Progress.Should().Be(progress);
    }

    [Fact]
    public void Given_RunningRun_When_Failing_Then_IsFailedWithTrimmedErrorAndFinishTime()
    {
        var run = RunIn(RetrainingRunStatus.Running);
        run.ReportProgress(RetrainingStage.TrainingSpam, 40);

        var result = run.Fail("  Out of memory  ", EndedAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(run);
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("Out of memory");
        run.FinishedAt.Should().Be(EndedAt);
        run.Progress.Should().Be(40);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_RunningRun_When_FailingWithBlankError_Then_ErrorIsNull(string error)
    {
        var run = RunIn(RetrainingRunStatus.Running);

        var result = run.Fail(error, EndedAt);

        result.IsSuccess.Should().BeTrue();
        run.Error.Should().BeNull();
    }

    [Fact]
    public void Given_RunningRun_When_FailingWithErrorLongerThanMax_Then_ErrorIsTrimmedAndCut()
    {
        var run = RunIn(RetrainingRunStatus.Running);
        var error = "  " + new string('e', RetrainingRun.MaxErrorLength) + "tail  ";

        run.Fail(error, EndedAt);

        run.Error.Should().Be(new string('e', RetrainingRun.MaxErrorLength));
    }

    [Fact]
    public void Given_RunningRun_When_FailingWithErrorOfExactlyMax_Then_ErrorIsKept()
    {
        var run = RunIn(RetrainingRunStatus.Running);
        var error = new string('e', RetrainingRun.MaxErrorLength - 1) + "x";

        run.Fail(error, EndedAt);

        run.Error.Should().Be(error);
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Queued)]
    [InlineData(RetrainingRunStatus.Succeeded)]
    [InlineData(RetrainingRunStatus.Failed)]
    [InlineData(RetrainingRunStatus.Interrupted)]
    public void Given_RunNotRunning_When_Failing_Then_ReturnsInvalidTransitionAndChangesNothing(RetrainingRunStatus status)
    {
        var run = RunIn(status);
        var error = run.Error;
        var finishedAt = run.FinishedAt;

        var result = run.Fail("Disk full", Later);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidTransition(status, RetrainingRunStatus.Failed));
        run.Status.Should().Be(status);
        run.Error.Should().Be(error);
        run.FinishedAt.Should().Be(finishedAt);
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Queued)]
    [InlineData(RetrainingRunStatus.Running)]
    public void Given_OpenRun_When_Interrupting_Then_IsInterruptedWithTrimmedReasonAndFinishTime(RetrainingRunStatus status)
    {
        var run = RunIn(status);
        var finishedAt = new DateTimeOffset(2026, 1, 1, 12, 30, 0, TimeSpan.FromHours(2));

        var result = run.Interrupt("  API restarted  ", finishedAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(run);
        run.Status.Should().Be(RetrainingRunStatus.Interrupted);
        run.Error.Should().Be("API restarted");
        run.FinishedAt.Should().Be(Later);
        run.FinishedAt!.Value.Offset.Should().Be(TimeSpan.Zero);
        run.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Given_OpenRun_When_InterruptingWithBlankReason_Then_ErrorIsNull()
    {
        var run = RunIn(RetrainingRunStatus.Running);

        run.Interrupt("   ", Later);

        run.Error.Should().BeNull();
    }

    [Fact]
    public void Given_OpenRun_When_InterruptingWithReasonLongerThanMax_Then_ReasonIsCut()
    {
        var run = RunIn(RetrainingRunStatus.Queued);

        run.Interrupt(new string('r', RetrainingRun.MaxErrorLength + 1), Later);

        run.Error.Should().Be(new string('r', RetrainingRun.MaxErrorLength));
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Succeeded)]
    [InlineData(RetrainingRunStatus.Failed)]
    [InlineData(RetrainingRunStatus.Interrupted)]
    public void Given_FinishedRun_When_Interrupting_Then_ReturnsInvalidTransitionAndChangesNothing(RetrainingRunStatus status)
    {
        var run = RunIn(status);
        var error = run.Error;
        var finishedAt = run.FinishedAt;

        var result = run.Interrupt("API restarted", Later);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidTransition(status, RetrainingRunStatus.Interrupted));
        run.Status.Should().Be(status);
        run.Error.Should().Be(error);
        run.FinishedAt.Should().Be(finishedAt);
    }

    // ---------- FailBeforeStart, timeouts (model retraining) ----------

    [Fact]
    public void Given_QueuedRun_When_FailingBeforeStart_Then_IsFailedWithTrimmedErrorAndFinishTimeAndNeverStarted()
    {
        var run = RunIn(RetrainingRunStatus.Queued);
        var finishedAt = new DateTimeOffset(2026, 1, 1, 12, 30, 0, TimeSpan.FromHours(2));

        var result = run.FailBeforeStart("  GitHub refused the dispatch  ", finishedAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(run);
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("GitHub refused the dispatch");
        run.FinishedAt.Should().Be(Later);
        run.FinishedAt!.Value.Offset.Should().Be(TimeSpan.Zero);
        run.StartedAt.Should().BeNull();
        run.Stage.Should().BeNull();
        run.Progress.Should().Be(0);
        run.IsOpen.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_QueuedRun_When_FailingBeforeStartWithBlankError_Then_ErrorIsNull(string error)
    {
        var run = RunIn(RetrainingRunStatus.Queued);

        var result = run.FailBeforeStart(error, Later);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().BeNull();
    }

    [Fact]
    public void Given_QueuedRun_When_FailingBeforeStartWithErrorLongerThanMax_Then_ErrorIsCut()
    {
        var run = RunIn(RetrainingRunStatus.Queued);

        run.FailBeforeStart(new string('d', RetrainingRun.MaxErrorLength + 1), Later);

        run.Error.Should().Be(new string('d', RetrainingRun.MaxErrorLength));
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Running)]
    [InlineData(RetrainingRunStatus.Succeeded)]
    [InlineData(RetrainingRunStatus.Failed)]
    [InlineData(RetrainingRunStatus.Interrupted)]
    public void Given_RunNotQueued_When_FailingBeforeStart_Then_ReturnsInvalidTransitionAndChangesNothing(
        RetrainingRunStatus status)
    {
        var run = RunIn(status);
        var error = run.Error;
        var finishedAt = run.FinishedAt;
        var startedAt = run.StartedAt;

        var result = run.FailBeforeStart("Dispatch failed", Later);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidTransition(status, RetrainingRunStatus.Failed));
        run.Status.Should().Be(status);
        run.Error.Should().Be(error);
        run.FinishedAt.Should().Be(finishedAt);
        run.StartedAt.Should().Be(startedAt);
    }

    [Fact]
    public void Given_RunFailedBeforeStart_When_Starting_Then_ReturnsInvalidTransition()
    {
        var run = RunIn(RetrainingRunStatus.Queued);
        run.FailBeforeStart("Dispatch failed", EndedAt);

        var result = run.Start(Later);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidTransition(RetrainingRunStatus.Failed, RetrainingRunStatus.Running));
        run.StartedAt.Should().BeNull();
    }

    [Fact]
    public void Given_Timeout_When_GettingQueuedTooLongMessage_Then_NamesTheMinutes()
    {
        var message = RetrainingRun.QueuedTooLongMessage(TimeSpan.FromMinutes(15));

        message.Should().Be("The run did not start within 15 minutes: the retraining worker never picked it up.");
    }

    [Fact]
    public void Given_Timeout_When_GettingRunningTooLongMessage_Then_NamesTheMinutes()
    {
        var message = RetrainingRun.RunningTooLongMessage(TimeSpan.FromMinutes(90));

        message.Should().Be("The run did not finish within 90 minutes: the retraining worker stopped without reporting.");
    }

    [Fact]
    public void Given_TimeoutOfTwoHours_When_GettingTheMessages_Then_TheTotalMinutesAreShown()
    {
        var timeout = TimeSpan.FromHours(2);

        var queued = RetrainingRun.QueuedTooLongMessage(timeout);
        var running = RetrainingRun.RunningTooLongMessage(timeout);

        queued.Should().StartWith("The run did not start within 120 minutes:");
        running.Should().StartWith("The run did not finish within 120 minutes:");
    }

    [Fact]
    public void Given_OneOpenIndexName_When_Reading_Then_IsTheNameOfThePartialUniqueIndex()
    {
        var name = RetrainingRun.OneOpenIndexName;

        name.Should().Be("IX_RetrainingRuns_OneOpen");
    }

    [Fact]
    public void Given_QueuedRunExactlyAtTimeout_When_CheckingQueuedLongerThan_Then_ReturnsFalse()
    {
        var run = RunIn(RetrainingRunStatus.Queued);

        var tooLong = run.IsQueuedLongerThan(TimeSpan.FromMinutes(15), Now.AddMinutes(15));

        tooLong.Should().BeFalse();
    }

    [Fact]
    public void Given_QueuedRunOneSecondPastTimeout_When_CheckingQueuedLongerThan_Then_ReturnsTrue()
    {
        var run = RunIn(RetrainingRunStatus.Queued);

        var tooLong = run.IsQueuedLongerThan(TimeSpan.FromMinutes(15), Now.AddMinutes(15).AddSeconds(1));

        tooLong.Should().BeTrue();
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Running)]
    [InlineData(RetrainingRunStatus.Succeeded)]
    [InlineData(RetrainingRunStatus.Failed)]
    [InlineData(RetrainingRunStatus.Interrupted)]
    public void Given_RunNotQueued_When_CheckingQueuedLongerThanLongAfter_Then_ReturnsFalse(RetrainingRunStatus status)
    {
        var run = RunIn(status);

        var tooLong = run.IsQueuedLongerThan(TimeSpan.FromMinutes(15), Now.AddDays(1));

        tooLong.Should().BeFalse();
    }

    [Fact]
    public void Given_RunningRunExactlyAtTimeout_When_CheckingRunningLongerThan_Then_ReturnsFalse()
    {
        var run = RunIn(RetrainingRunStatus.Running);

        var tooLong = run.IsRunningLongerThan(TimeSpan.FromMinutes(90), StartedAt.AddMinutes(90));

        tooLong.Should().BeFalse();
    }

    [Fact]
    public void Given_RunningRunOneSecondPastTimeout_When_CheckingRunningLongerThan_Then_ReturnsTrue()
    {
        var run = RunIn(RetrainingRunStatus.Running);

        var tooLong = run.IsRunningLongerThan(TimeSpan.FromMinutes(90), StartedAt.AddMinutes(90).AddSeconds(1));

        tooLong.Should().BeTrue();
    }

    [Fact]
    public void Given_RunningRunStartedLongAfterRequest_When_CheckingRunningLongerThan_Then_CountsFromTheStart()
    {
        var run = RetrainingRun.Queue(AdminId, Now).Value;
        run.Start(Now.AddMinutes(60));

        var tooLong = run.IsRunningLongerThan(TimeSpan.FromMinutes(90), Now.AddMinutes(120));

        tooLong.Should().BeFalse();
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Queued)]
    [InlineData(RetrainingRunStatus.Succeeded)]
    [InlineData(RetrainingRunStatus.Failed)]
    [InlineData(RetrainingRunStatus.Interrupted)]
    public void Given_RunNotRunning_When_CheckingRunningLongerThanLongAfter_Then_ReturnsFalse(RetrainingRunStatus status)
    {
        var run = RunIn(status);

        var tooLong = run.IsRunningLongerThan(TimeSpan.FromMinutes(90), Now.AddDays(1));

        tooLong.Should().BeFalse();
    }
}
