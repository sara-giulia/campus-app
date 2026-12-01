using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Common.ML;

// Starts the work of a retraining run that is already saved as Queued. The implementation is chosen by
// Ml:Retraining:Executor (Infrastructure/ML/Retraining): InProcess puts the run id in a queue read by a background
// service of the API; GitHubActions dispatches the retrain.yml workflow with the run id. Both end up in the same
// RetrainingRunner, which moves the run to Running, trains, applies the quality gate and saves the versions.
public interface IRetrainingExecutor
{
    /// <summary>
    /// Why no run can be started right now (Retraining.Disabled: switched off, or the GitHub settings or the
    /// training data are missing); null when it can.
    /// </summary>
    Error? Unavailable();

    /// <summary>
    /// Hands the run to the worker. A failure (the queue is full, GitHub refused the dispatch) is returned, not
    /// thrown, and the caller marks the run Failed.
    /// </summary>
    Task<Result<Guid>> DispatchAsync(Guid runId, CancellationToken ct);
}
