using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Common.Moderation;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Infrastructure.ML.Versions;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// Runs one retraining run from Queued to Succeeded (or Failed / Interrupted). The same class runs in the API
// (InProcessRetrainingService, Ml:Retraining:Executor = InProcess) and in the retrain.yml workflow
// (ml/CampusMarket.ML.Retrainer, Executor = GitHubActions), on the same repositories.
//  1. Queued -> Running (a run Queued for longer than QueuedTimeoutMinutes becomes Failed instead). The feedback is
//     read once and each model is checked against its minimum (RetrainingEligibility): a model without enough
//     feedback is skipped (recorded with the reason in ExampleCounts, no version); with no model left the run Fails.
//  2. Loading: the active versions of the trained models and their models, listings.csv and external.csv.
//  3. For each trained model: train the candidate (threshold re-chosen on validation), then measure the active version and
//     the candidate on the same sets, each at its own threshold. The stage and progress are saved at every step.
//  4. Saving, in one commit: per model a new version, Accepted with its artifact when the QualityGate passes,
//     Rejected with its reasons (and no artifact) otherwise; an audit entry for each (System); the run Succeeded.
//     Nothing is activated: an Admin activates an Accepted version with the existing endpoint.
// Any failure makes the run Failed with the message; a stop of the host makes it Interrupted. Nothing is saved
// half-way: the versions are only written in the final commit.
public sealed partial class RetrainingRunner(
    IServiceScopeFactory scopeFactory,
    IOptions<RetrainingOptions> options,
    IOptions<MlOptions> mlOptions,
    IOptions<CategorySuggestionOptions> categoryOptions,
    IOptions<SpamDetectionOptions> spamOptions,
    TimeProvider timeProvider,
    ILogger<RetrainingRunner> logger)
{
    public const string InterruptedByStopMessage = "The retraining worker stopped before the run finished.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>
    /// Runs the run with this id. Returns its final status, or null when it was not Queued (nothing done).
    /// Never throws for a failure of the run itself (the run is Failed instead); throws only when the database
    /// cannot be reached to record the outcome.
    /// </summary>
    public async Task<RetrainingRunStatus?> RunAsync(Guid runId, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            using var scope = scopeFactory.CreateScope();
            var work = new RunWork(scope.ServiceProvider);

            var run = await work.Runs.GetByIdAsync(runId, ct);
            if (run is null || run.Status != RetrainingRunStatus.Queued)
            {
                LogNotQueued(logger, runId, run?.Status);
                return null;
            }

            var settings = options.Value;
            var now = timeProvider.GetUtcNow();
            if (run.IsQueuedLongerThan(settings.QueuedTimeout, now))
            {
                run.FailBeforeStart(RetrainingRun.QueuedTooLongMessage(settings.QueuedTimeout), now);
                await work.UnitOfWork.CommitAsync(ct);
                LogQueuedTooLong(logger, runId);
                return run.Status;
            }

            // The examples are read once, here; the versions keep this moment as their CreatedAt, so the examples
            // added while the run trains count as new for the next run.
            var examples = await work.Examples.GetAllAsync(ct);
            var feedback = examples.Select(ModelRetrainer.From).ToList();
            var dataAt = timeProvider.GetUtcNow();

            // The data is read before the run starts, so a model whose sets cannot be trained on is skipped (with the
            // reason) instead of being fitted: a fit on a single category never returns.
            var dataPath = Path.Combine(AppContext.BaseDirectory, settings.DataPath);
            var retrainer = await TrainingThread.RunAsync(() =>
                ModelRetrainer.Load(dataPath, feedback, settings.FeedbackWeight, settings.FeedbackHoldoutPercent, ct));
            var counts = await CountAsync(work, examples, feedback, retrainer, settings, ct);

            // The run was checked Queued above and nothing has changed it since: Start cannot fail.
            run.Start(dataAt, counts.ToJson());
            await work.UnitOfWork.CommitAsync(ct);
            LogStarted(logger, runId, feedback.Count);
            foreach (var model in Enum.GetValues<MlModel>())
            {
                var modelCounts = counts.For(model);
                // A model that is not trained always has its reason (CountAsync).
                if (!modelCounts.Trained)
                    LogSkipped(logger, runId, model, modelCounts.SkipReason!);
            }

            if (counts.TrainedModels.Count == 0)
            {
                // The start handler checked the feedback, but the examples can change before the worker reads them,
                // and only the worker checks the training data.
                run.Fail("No model can be retrained any more: " +
                         string.Join(" ", Enum.GetValues<MlModel>().Select(m => counts.For(m).SkipReason)), timeProvider.GetUtcNow());
                await work.UnitOfWork.CommitAsync(ct);
                return run.Status;
            }

            await TrainAndSaveAsync(work, run, retrainer, counts.TrainedModels, dataAt, ct);
            LogFinished(logger, runId, run.Status, watch.Elapsed);
            return run.Status;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            LogStopped(logger, runId);
            return await EndAsync(runId, InterruptedByStopMessage, interrupted: true);
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex, runId);
            return await EndAsync(runId, Describe(ex), interrupted: false);
        }
        finally
        {
            // The training allocates a few hundred MB of short-lived arrays; give them back now, not at the next GC.
            // In-process mode runs inside the API (Render free plan, small RAM limit): compact the LOH after a run
            // so the working set drops back. Added in cf2b55bf; not related to the CI OOM fix (e62246d7).
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
    }

    /// <summary>
    /// Marks the run that is Queued or Running as Interrupted (the API started again while it was open).
    /// Returns its id, or null when there was none.
    /// </summary>
    public async Task<Guid?> InterruptOpenRunAsync(string reason, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var work = new RunWork(scope.ServiceProvider);
        var open = await work.Runs.GetOpenAsync(ct);
        if (open is null)
            return null;

        open.Interrupt(reason, timeProvider.GetUtcNow());
        await work.UnitOfWork.CommitAsync(ct);
        LogInterrupted(logger, open.Id, reason);
        return open.Id;
    }

    /// <summary>
    /// Fails the open run when it waited or ran too long (the watchdog). Returns the id of the run it failed.
    /// <paramref name="checkRunning"/> is false for the in-process runs, which end with the API anyway.
    /// </summary>
    public async Task<Guid?> FailStaleRunAsync(bool checkRunning, CancellationToken ct)
    {
        var settings = options.Value;
        using var scope = scopeFactory.CreateScope();
        var work = new RunWork(scope.ServiceProvider);
        var open = await work.Runs.GetOpenAsync(ct);
        if (open is null)
            return null;

        var now = timeProvider.GetUtcNow();
        if (open.IsQueuedLongerThan(settings.QueuedTimeout, now))
            open.FailBeforeStart(RetrainingRun.QueuedTooLongMessage(settings.QueuedTimeout), now);
        else if (checkRunning && open.IsRunningLongerThan(settings.RunningTimeout, now))
            open.Fail(RetrainingRun.RunningTooLongMessage(settings.RunningTimeout), now);
        else
            return null;

        await work.UnitOfWork.CommitAsync(ct);
        // Both messages are non-empty, so the failed run always has its Error.
        LogStale(logger, open.Id, open.Error!);
        return open.Id;
    }

    /// <summary>Fails the run if it is still open (the workflow was cancelled or crashed before the runner could).</summary>
    public async Task<bool> FailIfOpenAsync(Guid runId, string error, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var work = new RunWork(scope.ServiceProvider);
        var run = await work.Runs.GetByIdAsync(runId, ct);
        if (run is null || !run.IsOpen)
            return false;

        // An open run is Queued or Running, and each of the two can always be failed this way.
        var now = timeProvider.GetUtcNow();
        if (run.Status == RetrainingRunStatus.Queued)
            run.FailBeforeStart(error, now);
        else
            run.Fail(error, now);
        await work.UnitOfWork.CommitAsync(ct);
        return true;
    }

    private async Task TrainAndSaveAsync(
        RunWork work, RetrainingRun run, ModelRetrainer retrainer, IReadOnlyList<MlModel> models,
        DateTimeOffset dataAt, CancellationToken ct)
    {
        var settings = options.Value;

        // The active version of every trained model, read and checked before any training.
        var current = new Dictionary<MlModel, (ModelVersion Version, byte[] Bytes)>();
        foreach (var model in models)
        {
            var version = await work.Versions.GetActiveAsync(model, ct)
                          ?? throw new InvalidOperationException($"The {model} model has no active version to compare with.");
            current[model] = (version, await ModelBytes.ReadAsync(version, mlOptions.Value, () => work.Artifacts, ct));
        }

        await ProgressAsync(work, run, RetrainingStage.Loading, 10, ct);

        var gate = new QualityGate(settings.Gate);
        var feedbackSettings = new { feedbackWeight = settings.FeedbackWeight, holdoutPercent = settings.FeedbackHoldoutPercent };
        var results = new List<(CandidateModel Candidate, IReadOnlyList<string> Reasons, string Metrics, string KeyMetrics)>();

        if (current.TryGetValue(MlModel.Category, out var currentCategory))
        {
            var currentMinConfidence = currentCategory.Version.Settings.MinConfidence ?? categoryOptions.Value.MinConfidence;
            await ProgressAsync(work, run, RetrainingStage.TrainingCategory, 15, ct);
            var category = await TrainingThread.RunAsync(retrainer.TrainCategory);
            await ProgressAsync(work, run, RetrainingStage.EvaluatingCategory, 35, ct);
            var evaluation = await TrainingThread.RunAsync(() => (
                Current: retrainer.EvaluateCategory(retrainer.LoadModel(currentCategory.Bytes), currentMinConfidence),
                Candidate: retrainer.EvaluateCategory(category.Transformer, category.Settings.MinConfidence!.Value)));

            results.Add((category,
                gate.EvaluateCategory(ToGate(evaluation.Current), ToGate(evaluation.Candidate)),
                JsonSerializer.Serialize(new
                {
                    current = new { versionId = currentCategory.Version.Id, version = currentCategory.Version.Version, evaluation = evaluation.Current },
                    candidate = evaluation.Candidate,
                    feedback = feedbackSettings
                }, Json),
                KeyCategoryMetrics(evaluation.Current, evaluation.Candidate)));
        }

        if (current.TryGetValue(MlModel.Spam, out var currentSpam))
        {
            var currentThreshold = currentSpam.Version.Settings.Threshold ?? spamOptions.Value.Threshold;
            await ProgressAsync(work, run, RetrainingStage.TrainingSpam, 50, ct);
            var spam = await TrainingThread.RunAsync(retrainer.TrainSpam);
            await ProgressAsync(work, run, RetrainingStage.EvaluatingSpam, 75, ct);
            var evaluation = await TrainingThread.RunAsync(() => (
                Current: retrainer.EvaluateSpam(retrainer.LoadModel(currentSpam.Bytes), currentThreshold),
                Candidate: retrainer.EvaluateSpam(spam.Transformer, spam.Settings.Threshold!.Value)));

            results.Add((spam,
                gate.EvaluateSpam(ToGate(evaluation.Current), ToGate(evaluation.Candidate)),
                JsonSerializer.Serialize(new
                {
                    current = new { versionId = currentSpam.Version.Id, version = currentSpam.Version.Version, evaluation = evaluation.Current },
                    candidate = evaluation.Candidate,
                    feedback = feedbackSettings
                }, Json),
                KeySpamMetrics(evaluation.Current, evaluation.Candidate)));
        }

        await ProgressAsync(work, run, RetrainingStage.Saving, 90, ct);
        foreach (var (candidate, reasons, metrics, keyMetrics) in results)
            await SaveVersionAsync(new SaveVersionInput(work, run, candidate, reasons, dataAt, metrics, keyMetrics), ct);

        // The run is Running from Start to here: Complete cannot fail.
        run.Complete(timeProvider.GetUtcNow());

        // The versions of the trained models, their artifacts, the audit entries and the end of the run in one commit.
        await work.UnitOfWork.CommitAsync(ct);
    }

    // Everything SaveVersionAsync needs for one trained model: the scoped services and the run (ambient
    // state), the candidate and its gate reasons (the result of the training), the dataset moment and the
    // two JSON strings written to the version.
    private sealed record SaveVersionInput(
        RunWork Work,
        RetrainingRun Run,
        CandidateModel Candidate,
        IReadOnlyList<string> Reasons,
        DateTimeOffset DataAt,
        string Metrics,
        string KeyMetrics);

    private async Task SaveVersionAsync(SaveVersionInput input, CancellationToken ct)
    {
        var (work, run, candidate, reasons, dataAt, metrics, keyMetrics) = input;

        // The model has an active version (checked in TrainAndSaveAsync), so its history is never empty.
        var history = await work.Versions.GetByModelAsync(candidate.Model, ct);
        var number = history.Max(v => v.Version) + 1;

        var created = ModelVersion.CreateTrained(new TrainedModel(
            candidate.Model, number, run.Id, run.RequestedBy, dataAt, candidate.Algorithm, candidate.Settings, metrics,
            candidate.TrainRowCount, candidate.FeedbackRowCount, candidate.DatasetSha256,
            ModelArtifact.Sha256Of(candidate.Content)), reasons);
        if (created.IsFailure)
            throw new InvalidOperationException(created.Error.Message);
        var version = created.Value;
        work.Versions.Add(version);

        string details;
        if (version.Status == ModelVersionStatus.Accepted)
        {
            // Accepted, a saved model is never empty, and the version's SHA-256 was computed from this content.
            work.Artifacts.Add(ModelArtifact.Create(version, candidate.Content).Value);
            details = Inv($"{candidate.Model} v{number} accepted by the quality gate (run {run.Id}, requested by {run.RequestedBy}). {keyMetrics}");
        }
        else
        {
            details = Inv($"{candidate.Model} v{number} rejected by the quality gate (run {run.Id}): {string.Join("; ", reasons)}. {keyMetrics}");
        }

        work.AuditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
            timeProvider.GetUtcNow(), null, AuditActorRole.System,
            version.Status == ModelVersionStatus.Accepted ? AuditAction.ModelVersionAccepted : AuditAction.ModelVersionRejected,
            AuditTargetType.ModelVersion, version.Id.ToString(), details)));

        LogVersion(logger, run.Id, candidate.Model, number, version.Status);
    }

    private async Task ProgressAsync(RunWork work, RetrainingRun run, RetrainingStage stage, int progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // The run is Running and every stage passed here is defined: ReportProgress cannot fail.
        run.ReportProgress(stage, progress);
        await work.UnitOfWork.CommitAsync(ct);
        LogStage(logger, run.Id, stage, progress);
    }

    // The final state in a new scope: the scope of the run may hold changes that failed to save.
    private async Task<RetrainingRunStatus?> EndAsync(Guid runId, string message, bool interrupted)
    {
        using var scope = scopeFactory.CreateScope();
        var work = new RunWork(scope.ServiceProvider);
        var run = await work.Runs.GetByIdAsync(runId, CancellationToken.None);
        if (run is null || !run.IsOpen)
            return run?.Status;

        var now = timeProvider.GetUtcNow();
        if (interrupted)
            run.Interrupt(message, now);
        else if (run.Status == RetrainingRunStatus.Queued)
            run.FailBeforeStart(message, now);
        else
            run.Fail(message, now);

        await work.UnitOfWork.CommitAsync(CancellationToken.None);
        return run.Status;
    }

    private static CategoryGateMetrics ToGate(CategoryEvaluation evaluation) => new(
        evaluation.Validation.MicroAccuracy, evaluation.Validation.MacroF1, evaluation.Validation.AccuracyAtMinConfidence, evaluation.External.MicroAccuracy);

    private static SpamGateMetrics ToGate(SpamEvaluation evaluation) => new(
        evaluation.Validation.Auc ?? double.NaN, evaluation.Validation.F1AtThreshold, evaluation.External.FalsePositives, evaluation.External.FalseNegatives,
        evaluation.External.F1AtThreshold);

    private static string KeyCategoryMetrics(CategoryEvaluation current, CategoryEvaluation candidate) => string.Join(", ",
        Inv($"V.microAccuracy {candidate.Validation.MicroAccuracy:0.000} (active {current.Validation.MicroAccuracy:0.000})"),
        Inv($"V.macroF1 {candidate.Validation.MacroF1:0.000} (active {current.Validation.MacroF1:0.000})"),
        Inv($"E.microAccuracy {candidate.External.MicroAccuracy:0.000} (active {current.External.MicroAccuracy:0.000})"),
        Inv($"minConfidence {candidate.MinConfidence:0.00}."));

    private static string KeySpamMetrics(SpamEvaluation current, SpamEvaluation candidate) => string.Join(", ",
        Inv($"V.auc {candidate.Validation.Auc:0.000} (active {current.Validation.Auc:0.000})"),
        Inv($"V.f1AtThreshold {candidate.Validation.F1AtThreshold:0.000} (active {current.Validation.F1AtThreshold:0.000})"),
        Inv($"E.FP {candidate.External.FalsePositives} (active {current.External.FalsePositives})"),
        Inv($"E.FN {candidate.External.FalseNegatives} (active {current.External.FalseNegatives})"),
        Inv($"threshold {candidate.Threshold:0.00}."));

    // How many examples the run uses, per model (in train, in the holdout, per label), and which models it trains:
    // the same rules as the start handler, on the examples read for this run, then the check of the training data.
    private static async Task<RetrainingExampleCounts> CountAsync(
        RunWork work, IReadOnlyList<TrainingExample> examples, IReadOnlyList<FeedbackExample> feedback,
        ModelRetrainer retrainer, RetrainingOptions settings, CancellationToken ct)
    {
        var perModel = new Dictionary<MlModel, ModelFeedbackCounts>();
        foreach (var model in Enum.GetValues<MlModel>())
        {
            var history = await work.Versions.GetByModelAsync(model, ct);
            var count = RetrainingEligibility.Count(model, examples, RetrainingEligibility.LastTrainedAt(history));
            var problems = RetrainingEligibility.ProblemsOf(count, settings.Minimums);
            if (problems.Count == 0)
                problems = retrainer.DataProblemsOf(model);
            var holdout = feedback.Count(f => f.Model == model && ModelRetrainer.IsHoldout(f.ListingId, settings.FeedbackHoldoutPercent));
            perModel[model] = new ModelFeedbackCounts(
                count.Total, count.New, count.Total - holdout, holdout, count.PerLabel,
                Trained: problems.Count == 0,
                SkipReason: problems.Count == 0 ? null : string.Join(" ", problems));
        }

        return new RetrainingExampleCounts(perModel[MlModel.Category], perModel[MlModel.Spam], settings.FeedbackWeight);
    }

    // The message only: a stack trace is in the log, not in the run the Admin page shows.
    private static string Describe(Exception ex) =>
        ex is FileNotFoundException or InvalidOperationException ? ex.Message : $"{ex.GetType().Name}: {ex.Message}";

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    // The scoped services of one run.
    private sealed class RunWork(IServiceProvider services)
    {
        public IRetrainingRunRepository Runs { get; } = services.GetRequiredService<IRetrainingRunRepository>();
        public ITrainingExampleRepository Examples { get; } = services.GetRequiredService<ITrainingExampleRepository>();
        public IModelVersionRepository Versions { get; } = services.GetRequiredService<IModelVersionRepository>();
        public IModelArtifactRepository Artifacts { get; } = services.GetRequiredService<IModelArtifactRepository>();
        public IAuditLogRepository AuditLog { get; } = services.GetRequiredService<IAuditLogRepository>();
        public IUnitOfWork UnitOfWork { get; } = services.GetRequiredService<IUnitOfWork>();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Retraining run {RunId} started with {Examples} feedback examples.")]
    private static partial void LogStarted(ILogger logger, Guid runId, int examples);

    [LoggerMessage(Level = LogLevel.Information, Message = "Retraining run {RunId}: {Model} skipped: {Reason}")]
    private static partial void LogSkipped(ILogger logger, Guid runId, MlModel model, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Retraining run {RunId}: {Stage} ({Progress}%).")]
    private static partial void LogStage(ILogger logger, Guid runId, RetrainingStage stage, int progress);

    [LoggerMessage(Level = LogLevel.Information, Message = "Retraining run {RunId}: {Model} v{Version} {Status}.")]
    private static partial void LogVersion(ILogger logger, Guid runId, MlModel model, int version, ModelVersionStatus status);

    [LoggerMessage(Level = LogLevel.Information, Message = "Retraining run {RunId} ended {Status} after {Elapsed}.")]
    private static partial void LogFinished(ILogger logger, Guid runId, RetrainingRunStatus status, TimeSpan elapsed);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retraining run {RunId} was not started: it is {Status} (expected Queued).")]
    private static partial void LogNotQueued(ILogger logger, Guid runId, RetrainingRunStatus? status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retraining run {RunId} waited too long in the queue and was failed.")]
    private static partial void LogQueuedTooLong(ILogger logger, Guid runId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retraining run {RunId} was stopped with the host.")]
    private static partial void LogStopped(ILogger logger, Guid runId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retraining run {RunId} was interrupted: {Reason}")]
    private static partial void LogInterrupted(ILogger logger, Guid runId, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retraining run {RunId} failed by the watchdog: {Error}")]
    private static partial void LogStale(ILogger logger, Guid runId, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Retraining run {RunId} failed.")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid runId);
}
