using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRun;

// Pure query: one run (the page polls it while it is Queued or Running) and the versions it produced,
// with the gate result. No IUnitOfWork.
public sealed class GetRetrainingRunHandler(IRetrainingRunRepository runs, IModelVersionRepository versions)
    : IQueryHandler<GetRetrainingRunQuery, RetrainingRunItem>
{
    public async Task<Result<RetrainingRunItem>> HandleAsync(GetRetrainingRunQuery query, CancellationToken ct)
    {
        var run = await runs.GetByIdAsync(query.RunId, ct);
        if (run is null)
            return Result<RetrainingRunItem>.Failure(RetrainingErrors.RunNotFound(query.RunId));

        var produced = new List<RetrainingRunVersion>();
        if (run.Status == RetrainingRunStatus.Succeeded)
        {
            // A run creates one version per model; the history of a model is small (one row per run).
            foreach (var model in Enum.GetValues<MlModel>())
            {
                var history = await versions.GetByModelAsync(model, ct);
                produced.AddRange(history.Where(v => v.RunId == run.Id).Select(RetrainingRunVersion.From));
            }
        }

        return RetrainingRunItem.From(run, produced);
    }
}
