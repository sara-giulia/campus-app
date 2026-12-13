using System.Globalization;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.TrainingExamples;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.Admin.Retraining.StartRetraining;

// Queues one retraining of the Category and Spam models and hands it to the executor (in-process or GitHub Actions).
// Before anything is saved:
//  - 503 Retraining.Disabled when retraining is switched off or its executor is not configured;
//  - 409 Retraining.AlreadyRunning when a run is Queued or Running (a Queued run older than QueuedTimeoutMinutes is
//    failed first, so a lost dispatch does not block retraining forever);
//  - 400 Retraining.NotEnoughExamples only when NO model has enough feedback (Ml:Retraining minimums, per model).
//    When only one model has enough, the run trains that one and skips the other (the worker decides again on the
//    examples it reads and records the skip and its reason on the run).
// Then the run (Queued) and its audit entry are saved in one commit; the partial unique index catches two Admins
// starting at the same moment (409). Only after the commit the run is dispatched; when that fails the run becomes
// Failed with the reason and the Admin gets the error (503).
public sealed class StartRetrainingHandler(
    IRetrainingRunRepository runs,
    ITrainingExampleRepository examples,
    IModelVersionRepository versions,
    IRetrainingExecutor executor,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    IOptions<RetrainingOptions> options,
    TimeProvider timeProvider)
    : ICommandHandler<StartRetrainingCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(StartRetrainingCommand command, CancellationToken ct)
    {
        if (executor.Unavailable() is { } unavailable)
            return Result<Guid>.Failure(unavailable);

        var settings = options.Value;
        var now = timeProvider.GetUtcNow();

        var open = await runs.GetOpenAsync(ct);
        if (open is not null)
        {
            if (!open.IsQueuedLongerThan(settings.QueuedTimeout, now))
                return Result<Guid>.Failure(RetrainingErrors.AlreadyRunning(open.Id));

            open.FailBeforeStart(RetrainingRun.QueuedTooLongMessage(settings.QueuedTimeout), now);
            await unitOfWork.CommitAsync(ct);
        }

        var all = await examples.GetAllAsync(ct);
        var counts = new List<ModelExampleCount>();
        foreach (var model in Enum.GetValues<MlModel>())
        {
            var history = await versions.GetByModelAsync(model, ct);
            counts.Add(RetrainingEligibility.Count(model, all, RetrainingEligibility.LastTrainedAt(history)));
        }

        var problems = counts.ToDictionary(c => c.Model, c => RetrainingEligibility.ProblemsOf(c, settings.Minimums));
        if (problems.Values.All(p => p.Count > 0))
            return Result<Guid>.Failure(RetrainingErrors.NotEnoughExamples(problems.Values.SelectMany(p => p).ToList()));

        var queued = RetrainingRun.Queue(command.AdminId, now);
        if (queued.IsFailure)
            return Result<Guid>.Failure(queued.Error);
        var run = queued.Value;

        runs.Add(run);
        auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
            now, command.AdminId, AuditActorRole.Admin, AuditAction.ModelRetrainingStarted,
            AuditTargetType.RetrainingRun, run.Id.ToString(), Describe(counts, problems, settings.Executor))));

        try
        {
            await unitOfWork.CommitAsync(ct);
        }
        catch (UniqueConstraintException ex) when (ex.ConstraintName == RetrainingRun.OneOpenIndexName)
        {
            return Result<Guid>.Failure(RetrainingErrors.AlreadyRunning(null));
        }

        // Not cancelled with the request: the run is saved, so it must either reach the worker or be failed.
        var dispatched = await executor.DispatchAsync(run.Id, CancellationToken.None);
        if (dispatched.IsFailure)
        {
            run.FailBeforeStart(dispatched.Error.Message, timeProvider.GetUtcNow());
            await unitOfWork.CommitAsync(CancellationToken.None);
            return Result<Guid>.Failure(dispatched.Error);
        }

        return run.Id;
    }

    // "Category: 25 new of 30; Spam: 3 new of 28 (not spam 16, spam 12), skipped; executor InProcess"
    private static string Describe(
        IEnumerable<ModelExampleCount> counts, Dictionary<MlModel, IReadOnlyList<string>> problems,
        RetrainingExecutorKind executor)
    {
        var parts = counts.Select(c =>
        {
            var text = string.Create(CultureInfo.InvariantCulture, $"{c.Model}: {c.New} new of {c.Total}");
            if (c.Model == MlModel.Spam)
                text += " (" + string.Join(", ", c.PerLabel.Select(p => $"{p.Key} {p.Value}")) + ")";
            return problems[c.Model].Count > 0 ? text + ", skipped" : text;
        });
        return string.Join("; ", parts) + $"; executor {executor}";
    }
}
