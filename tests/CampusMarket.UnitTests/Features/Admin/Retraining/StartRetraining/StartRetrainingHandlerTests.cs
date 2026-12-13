using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Features.Admin.Retraining.StartRetraining;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Admin.Retraining.StartRetraining;

public class StartRetrainingHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset DispatchedAt = Now.AddSeconds(5);
    private static readonly DateTimeOffset ExamplesAt = Now.AddDays(-1);
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherAdminId = new("44444444-4444-4444-4444-444444444444");
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OldRunId = new("55555555-5555-5555-5555-555555555555");
    private static readonly string Sha = new('a', 64);
    private static readonly string[] NoReasons = [];
    private static readonly Error Disabled =
        Error.Unavailable("Retraining.Disabled", "Retraining is switched off on this server (Ml:Retraining:Enabled).");
    private static readonly Error DispatchFailed =
        Error.Unavailable("Retraining.DispatchFailed", "GitHub refused the workflow dispatch (status 422).");

    private sealed record Setup(
        FakeRetrainingRunRepository Runs,
        FakeTrainingExampleRepository Examples,
        FakeModelVersionRepository Versions,
        FakeRetrainingExecutor Executor,
        FakeAuditLogRepository AuditLog,
        FakeUnitOfWork UnitOfWork,
        MovableTimeProvider Clock,
        StartRetrainingHandler Handler);

    private static Setup Build(
        RetrainingExecutorKind executorKind = RetrainingExecutorKind.InProcess, int queuedTimeoutMinutes = 15)
    {
        var runs = new FakeRetrainingRunRepository();
        var examples = new FakeTrainingExampleRepository();
        var versions = new FakeModelVersionRepository();
        var executor = new FakeRetrainingExecutor();
        var auditLog = new FakeAuditLogRepository();
        var unitOfWork = new FakeUnitOfWork();
        var clock = new MovableTimeProvider(Now);
        var options = Options.Create(new RetrainingOptions
        {
            Enabled = true,
            Executor = executorKind,
            MinNewExamples = 2,
            MinSpamPerLabel = 1,
            MinCategoryExamples = 2,
            QueuedTimeoutMinutes = queuedTimeoutMinutes
        });
        var handler = new StartRetrainingHandler(
            runs, examples, versions, executor, auditLog, unitOfWork, options, clock);
        return new Setup(runs, examples, versions, executor, auditLog, unitOfWork, clock, handler);
    }

    private static Listing BuildListing(Category category = Category.Textbook) =>
        Listing.Create(new Listing.NewListing(SellerId, "Algebra book", category, Condition.Good, 25m, ExamplesAt, "Second edition")).Value;

    private static void SeedCategoryExamples(Setup setup)
    {
        setup.Examples.Items.Add(
            TrainingExample.ForCategoryChoice(BuildListing(Category.Notes), "Other", SellerId, ExamplesAt).Value);
        setup.Examples.Items.Add(
            TrainingExample.ForCategoryChoice(BuildListing(Category.Textbook), "Other", SellerId, ExamplesAt).Value);
    }

    private static void SeedSpamExamples(Setup setup)
    {
        setup.Examples.Items.Add(TrainingExample.ForSpamDecision(BuildListing(), true, AdminId, ExamplesAt).Value);
        setup.Examples.Items.Add(TrainingExample.ForSpamDecision(BuildListing(), false, AdminId, ExamplesAt).Value);
    }

    private static Setup BuildWithEnoughFeedback(
        RetrainingExecutorKind executorKind = RetrainingExecutorKind.InProcess, int queuedTimeoutMinutes = 15)
    {
        var setup = Build(executorKind, queuedTimeoutMinutes);
        SeedCategoryExamples(setup);
        SeedSpamExamples(setup);
        return setup;
    }

    private static ModelVersion TrainedVersion(MlModel model, DateTimeOffset createdAt) =>
        ModelVersion.CreateTrained(
            new TrainedModel(model, 2, OldRunId, AdminId, createdAt, "SdcaMaximumEntropy", ModelSettings.None, null,
                100, 5, Sha, Sha),
            NoReasons).Value;

    private static RetrainingRun QueuedRun(DateTimeOffset requestedAt) =>
        RetrainingRun.Queue(OtherAdminId, requestedAt).Value;

    private static RetrainingRun RunningRun(DateTimeOffset requestedAt)
    {
        var run = QueuedRun(requestedAt);
        run.Start(requestedAt.AddMinutes(1));
        return run;
    }

    private static Task<Result<Guid>> Handle(Setup setup, Guid? adminId = null) =>
        setup.Handler.HandleAsync(new StartRetrainingCommand(adminId ?? AdminId), CancellationToken.None);

    // ---------- Success ----------

    [Fact]
    public async Task Given_BothModelsHaveEnoughFeedback_When_Handling_Then_ReturnsTheIdOfTheQueuedRun()
    {
        var setup = BuildWithEnoughFeedback();

        var result = await Handle(setup);

        result.IsSuccess.Should().BeTrue();
        setup.Runs.Items.Should().ContainSingle();
        var run = setup.Runs.Items[0];
        result.Value.Should().Be(run.Id);
        run.Status.Should().Be(RetrainingRunStatus.Queued);
        run.RequestedBy.Should().Be(AdminId);
        run.RequestedAt.Should().Be(Now);
        run.Error.Should().BeNull();
        setup.Runs.AddCount.Should().Be(1);
        setup.UnitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_BothModelsHaveEnoughFeedback_When_Handling_Then_AddsOneAuditEntryWithEveryField()
    {
        var setup = BuildWithEnoughFeedback();

        var result = await Handle(setup);

        result.IsSuccess.Should().BeTrue();
        setup.AuditLog.Items.Should().ContainSingle();
        var entry = setup.AuditLog.Items[0];
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.ModelRetrainingStarted);
        entry.TargetType.Should().Be(AuditTargetType.RetrainingRun);
        entry.TargetId.Should().Be(result.Value.ToString());
        entry.Details.Should().Be("Category: 2 new of 2; Spam: 2 new of 2 (not spam 1, spam 1); executor InProcess");
    }

    [Fact]
    public async Task Given_GitHubActionsExecutor_When_Handling_Then_TheAuditDetailsNameIt()
    {
        var setup = BuildWithEnoughFeedback(RetrainingExecutorKind.GitHubActions);

        await Handle(setup);

        setup.AuditLog.Items.Should().ContainSingle()
            .Which.Details.Should().Be(
                "Category: 2 new of 2; Spam: 2 new of 2 (not spam 1, spam 1); executor GitHubActions");
    }

    [Fact]
    public async Task Given_BothModelsHaveEnoughFeedback_When_Handling_Then_DispatchesTheRunOnceAfterTheCommit()
    {
        var setup = BuildWithEnoughFeedback();
        var saveCountAtDispatch = -1;
        var statusAtDispatch = RetrainingRunStatus.Failed;
        setup.Executor.OnDispatch = id =>
        {
            saveCountAtDispatch = setup.UnitOfWork.SaveCount;
            statusAtDispatch = setup.Runs.Items.Single(r => r.Id == id).Status;
        };

        var result = await Handle(setup);

        setup.Executor.Dispatched.Should().Equal(result.Value);
        saveCountAtDispatch.Should().Be(1);
        statusAtDispatch.Should().Be(RetrainingRunStatus.Queued);
    }

    [Fact]
    public async Task Given_CancellableRequest_When_Handling_Then_TheDispatchIsNotCancelledWithTheRequest()
    {
        var setup = BuildWithEnoughFeedback();
        using var cts = new CancellationTokenSource();

        await setup.Handler.HandleAsync(new StartRetrainingCommand(AdminId), cts.Token);

        setup.Executor.LastToken.Should().Be(CancellationToken.None);
    }

    [Fact]
    public async Task Given_OnlyCategoryHasEnoughFeedback_When_Handling_Then_QueuesTheRunAndTheAuditSaysSpamIsSkipped()
    {
        var setup = Build();
        SeedCategoryExamples(setup);

        var result = await Handle(setup);

        result.IsSuccess.Should().BeTrue();
        setup.Runs.Items.Should().ContainSingle();
        setup.AuditLog.Items.Should().ContainSingle()
            .Which.Details.Should().Be("Category: 2 new of 2; Spam: 0 new of 0 (), skipped; executor InProcess");
        setup.Executor.Dispatched.Should().Equal(result.Value);
    }

    [Fact]
    public async Task Given_OnlySpamHasEnoughFeedback_When_Handling_Then_QueuesTheRunAndTheAuditSaysCategoryIsSkipped()
    {
        var setup = Build();
        SeedSpamExamples(setup);

        var result = await Handle(setup);

        result.IsSuccess.Should().BeTrue();
        setup.AuditLog.Items.Should().ContainSingle()
            .Which.Details.Should().Be(
                "Category: 0 new of 0, skipped; Spam: 2 new of 2 (not spam 1, spam 1); executor InProcess");
    }

    [Fact]
    public async Task Given_CategoryRetrainedAfterItsExamples_When_Handling_Then_OnlyItsNewExamplesCountAndItIsSkipped()
    {
        var setup = BuildWithEnoughFeedback();
        setup.Versions.Items.Add(TrainedVersion(MlModel.Category, ExamplesAt.AddHours(1)));
        setup.Versions.Items.Add(TrainedVersion(MlModel.Spam, ExamplesAt.AddHours(-1)));

        var result = await Handle(setup);

        result.IsSuccess.Should().BeTrue();
        setup.AuditLog.Items.Should().ContainSingle()
            .Which.Details.Should().Be(
                "Category: 0 new of 2, skipped; Spam: 2 new of 2 (not spam 1, spam 1); executor InProcess");
    }

    [Fact]
    public async Task Given_SpamRetrainedAfterItsExamples_When_Handling_Then_SpamIsSkippedAndCategoryIsNot()
    {
        var setup = BuildWithEnoughFeedback();
        setup.Versions.Items.Add(TrainedVersion(MlModel.Spam, ExamplesAt.AddHours(1)));

        var result = await Handle(setup);

        result.IsSuccess.Should().BeTrue();
        setup.AuditLog.Items.Should().ContainSingle()
            .Which.Details.Should().Be(
                "Category: 2 new of 2; Spam: 0 new of 2 (not spam 1, spam 1), skipped; executor InProcess");
    }

    [Fact]
    public async Task Given_FinishedRunsOnly_When_Handling_Then_TheyDoNotBlockANewRun()
    {
        var setup = BuildWithEnoughFeedback();
        var failed = QueuedRun(Now.AddDays(-1));
        failed.FailBeforeStart("Dispatch failed", Now.AddDays(-1));
        setup.Runs.Items.Add(failed);

        var result = await Handle(setup);

        result.IsSuccess.Should().BeTrue();
        setup.Runs.Items.Should().HaveCount(2);
        failed.Status.Should().Be(RetrainingRunStatus.Failed);
        setup.UnitOfWork.SaveCount.Should().Be(1);
    }

    // ---------- 400: no model has enough feedback ----------

    [Fact]
    public async Task Given_NoModelHasEnoughFeedback_When_Handling_Then_ReturnsNotEnoughExamplesWithEveryProblem()
    {
        var setup = Build();

        var result = await Handle(setup);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Retraining.NotEnoughExamples",
            "No model has enough feedback to be retrained. " +
            "Category: 0 new examples since the last retraining, at least 2 needed. " +
            "Category: 0 examples, at least 2 needed. " +
            "Spam: 0 new examples since the last retraining, at least 2 needed. " +
            "Spam: 0 'spam' examples, at least 1 needed. " +
            "Spam: 0 'not spam' examples, at least 1 needed.",
            ErrorType.Validation));
    }

    [Fact]
    public async Task Given_NoModelHasEnoughFeedback_When_Handling_Then_SavesAuditsAndDispatchesNothing()
    {
        var setup = Build();

        await Handle(setup);

        setup.Runs.Items.Should().BeEmpty();
        setup.AuditLog.Items.Should().BeEmpty();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.Executor.Dispatched.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_BothModelsRetrainedAfterTheirExamples_When_Handling_Then_ReturnsNotEnoughExamples()
    {
        var setup = BuildWithEnoughFeedback();
        setup.Versions.Items.Add(TrainedVersion(MlModel.Category, Now));
        setup.Versions.Items.Add(TrainedVersion(MlModel.Spam, Now));

        var result = await Handle(setup);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Retraining.NotEnoughExamples",
            "No model has enough feedback to be retrained. " +
            "Category: 0 new examples since the last retraining, at least 2 needed. " +
            "Spam: 0 new examples since the last retraining, at least 2 needed.",
            ErrorType.Validation));
        setup.Runs.Items.Should().BeEmpty();
    }

    // ---------- 503: disabled ----------

    [Fact]
    public async Task Given_ExecutorUnavailable_When_Handling_Then_ReturnsItsErrorBeforeReadingAnything()
    {
        var setup = BuildWithEnoughFeedback();
        setup.Executor.UnavailableError = Disabled;

        var result = await Handle(setup);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Disabled);
        setup.Runs.GetOpenCount.Should().Be(0);
        setup.Runs.Items.Should().BeEmpty();
        setup.AuditLog.Items.Should().BeEmpty();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.Executor.Dispatched.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ExecutorUnavailableAndAStaleQueuedRun_When_Handling_Then_TheStaleRunIsNotTouched()
    {
        var setup = BuildWithEnoughFeedback();
        setup.Executor.UnavailableError = Disabled;
        var stale = QueuedRun(Now.AddHours(-1));
        setup.Runs.Items.Add(stale);

        var result = await Handle(setup);

        result.Error.Code.Should().Be("Retraining.Disabled");
        stale.Status.Should().Be(RetrainingRunStatus.Queued);
    }

    // ---------- 409: already running ----------

    [Fact]
    public async Task Given_RunningRun_When_Handling_Then_ReturnsAlreadyRunningWithItsId()
    {
        var setup = BuildWithEnoughFeedback();
        var open = RunningRun(Now.AddMinutes(-5));
        setup.Runs.Items.Add(open);

        var result = await Handle(setup);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Retraining.AlreadyRunning",
            $"Retraining run '{open.Id}' is still queued or running; wait for it to finish.",
            ErrorType.Conflict));
    }

    [Fact]
    public async Task Given_RunningRun_When_Handling_Then_SavesAuditsAndDispatchesNothing()
    {
        var setup = BuildWithEnoughFeedback();
        var open = RunningRun(Now.AddMinutes(-5));
        setup.Runs.Items.Add(open);

        await Handle(setup);

        setup.Runs.Items.Should().ContainSingle().Which.Should().BeSameAs(open);
        open.Status.Should().Be(RetrainingRunStatus.Running);
        setup.AuditLog.Items.Should().BeEmpty();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.Executor.Dispatched.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RunningRunOlderThanTheQueuedTimeout_When_Handling_Then_ItIsNotFailedAndBlocks()
    {
        var setup = BuildWithEnoughFeedback();
        var open = RunningRun(Now.AddHours(-2));
        setup.Runs.Items.Add(open);

        var result = await Handle(setup);

        result.Error.Code.Should().Be("Retraining.AlreadyRunning");
        open.Status.Should().Be(RetrainingRunStatus.Running);
        open.FinishedAt.Should().BeNull();
        setup.UnitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_QueuedRunExactlyAtTheTimeout_When_Handling_Then_ReturnsAlreadyRunningAndKeepsItQueued()
    {
        var setup = BuildWithEnoughFeedback();
        var open = QueuedRun(Now.AddMinutes(-15));
        setup.Runs.Items.Add(open);

        var result = await Handle(setup);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Retraining.AlreadyRunning",
            $"Retraining run '{open.Id}' is still queued or running; wait for it to finish.",
            ErrorType.Conflict));
        open.Status.Should().Be(RetrainingRunStatus.Queued);
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.Runs.Items.Should().ContainSingle();
    }

    // ---------- A stale Queued run is cleared first ----------

    [Fact]
    public async Task Given_QueuedRunPastTheTimeout_When_Handling_Then_FailsItAndQueuesANewRun()
    {
        var setup = BuildWithEnoughFeedback();
        var stale = QueuedRun(Now.AddMinutes(-15).AddSeconds(-1));
        setup.Runs.Items.Add(stale);

        var result = await Handle(setup);

        result.IsSuccess.Should().BeTrue();
        stale.Status.Should().Be(RetrainingRunStatus.Failed);
        stale.Error.Should().Be(
            "The run did not start within 15 minutes: the retraining worker never picked it up.");
        stale.FinishedAt.Should().Be(Now);
        setup.Runs.Items.Should().HaveCount(2);
        result.Value.Should().NotBe(stale.Id);
        setup.Runs.Items.Single(r => r.Id == result.Value).Status.Should().Be(RetrainingRunStatus.Queued);
        setup.UnitOfWork.SaveCount.Should().Be(2);
        setup.Executor.Dispatched.Should().Equal(result.Value);
    }

    [Fact]
    public async Task Given_ConfiguredQueuedTimeout_When_Handling_Then_UsesItForTheCheckAndTheMessage()
    {
        var setup = BuildWithEnoughFeedback(queuedTimeoutMinutes: 5);
        var stale = QueuedRun(Now.AddMinutes(-6));
        setup.Runs.Items.Add(stale);

        var result = await Handle(setup);

        result.IsSuccess.Should().BeTrue();
        stale.Status.Should().Be(RetrainingRunStatus.Failed);
        stale.Error.Should().Be(
            "The run did not start within 5 minutes: the retraining worker never picked it up.");
    }

    [Fact]
    public async Task Given_StaleQueuedRunAndNotEnoughFeedback_When_Handling_Then_TheStaleRunIsStillFailedAndSaved()
    {
        var setup = Build();
        var stale = QueuedRun(Now.AddHours(-1));
        setup.Runs.Items.Add(stale);

        var result = await Handle(setup);

        result.Error.Code.Should().Be("Retraining.NotEnoughExamples");
        stale.Status.Should().Be(RetrainingRunStatus.Failed);
        setup.UnitOfWork.SaveCount.Should().Be(1);
        setup.Runs.Items.Should().ContainSingle();
        setup.AuditLog.Items.Should().BeEmpty();
        setup.Executor.Dispatched.Should().BeEmpty();
    }

    // ---------- Invalid admin id ----------

    [Fact]
    public async Task Given_EmptyAdminId_When_Handling_Then_ReturnsRequestedByEmptyAndSavesNothing()
    {
        var setup = BuildWithEnoughFeedback();

        var result = await Handle(setup, Guid.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "RetrainingRun.RequestedByEmpty", "Requested by must not be empty.", ErrorType.Validation));
        setup.Runs.Items.Should().BeEmpty();
        setup.AuditLog.Items.Should().BeEmpty();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.Executor.Dispatched.Should().BeEmpty();
    }

    // ---------- 409 from the unique index (two Admins at the same moment) ----------

    [Fact]
    public async Task Given_CommitRefusedByTheOneOpenIndex_When_Handling_Then_ReturnsAlreadyRunningWithoutAnId()
    {
        var setup = BuildWithEnoughFeedback();
        setup.UnitOfWork.CommitException =
            new UniqueConstraintException(RetrainingRun.OneOpenIndexName, new InvalidOperationException("23505"));

        var result = await Handle(setup);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Retraining.AlreadyRunning",
            "Another retraining run was started at the same moment; wait for it to finish.",
            ErrorType.Conflict));
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.Executor.Dispatched.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_CommitRefusedByAnotherUniqueIndex_When_Handling_Then_TheExceptionGoesOnAndNothingIsDispatched()
    {
        var setup = BuildWithEnoughFeedback();
        setup.UnitOfWork.CommitException =
            new UniqueConstraintException("IX_Members_Email", new InvalidOperationException("23505"));

        var act = () => Handle(setup);

        await act.Should().ThrowAsync<UniqueConstraintException>()
            .Where(e => e.ConstraintName == "IX_Members_Email");
        setup.Executor.Dispatched.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_CommitRefusedByAnUnknownConstraint_When_Handling_Then_TheExceptionGoesOn()
    {
        var setup = BuildWithEnoughFeedback();
        setup.UnitOfWork.CommitException = new UniqueConstraintException(null, new InvalidOperationException("23505"));

        var act = () => Handle(setup);

        await act.Should().ThrowAsync<UniqueConstraintException>();
        setup.Executor.Dispatched.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_CommitFailsWithAnotherException_When_Handling_Then_TheExceptionGoesOn()
    {
        var setup = BuildWithEnoughFeedback();
        setup.UnitOfWork.CommitException = new InvalidOperationException("Database down");

        var act = () => Handle(setup);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Database down");
        setup.Executor.Dispatched.Should().BeEmpty();
    }

    // ---------- Dispatch failed ----------

    [Fact]
    public async Task Given_DispatchFails_When_Handling_Then_ReturnsTheDispatchError()
    {
        var setup = BuildWithEnoughFeedback();
        setup.Executor.DispatchError = DispatchFailed;

        var result = await Handle(setup);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(DispatchFailed);
    }

    [Fact]
    public async Task Given_DispatchFails_When_Handling_Then_MarksTheRunFailedWithTheReasonAtTheTimeOfTheFailure()
    {
        var setup = BuildWithEnoughFeedback();
        setup.Executor.DispatchError = DispatchFailed;
        setup.Executor.OnDispatch = _ => setup.Clock.Now = DispatchedAt;

        await Handle(setup);

        var run = setup.Runs.Items.Should().ContainSingle().Subject;
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("GitHub refused the workflow dispatch (status 422).");
        run.RequestedAt.Should().Be(Now);
        run.FinishedAt.Should().Be(DispatchedAt);
        run.StartedAt.Should().BeNull();
        setup.UnitOfWork.SaveCount.Should().Be(2);
        setup.Executor.Dispatched.Should().Equal(run.Id);
    }

    [Fact]
    public async Task Given_DispatchFails_When_Handling_Then_TheStartIsStillAudited()
    {
        var setup = BuildWithEnoughFeedback();
        setup.Executor.DispatchError = DispatchFailed;

        await Handle(setup);

        var run = setup.Runs.Items.Should().ContainSingle().Subject;
        setup.AuditLog.Items.Should().ContainSingle()
            .Which.TargetId.Should().Be(run.Id.ToString());
    }
}
