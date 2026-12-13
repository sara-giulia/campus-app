using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.Common;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// InProcess: the run is trained by InProcessRetrainingService in this API process.
public sealed class InProcessRetrainingExecutor(RetrainingQueue queue, IOptions<RetrainingOptions> options) : IRetrainingExecutor
{
    public Error? Unavailable()
    {
        var dataPath = Path.Combine(AppContext.BaseDirectory, options.Value.DataPath);
        if (!File.Exists(Path.Combine(dataPath, "listings.csv")) || !File.Exists(Path.Combine(dataPath, "external.csv")))
            return RetrainingExecutorErrors.Disabled(
                "The training data (listings.csv and external.csv) is not on this server (Ml:Retraining:DataPath).");
        return null;
    }

    public Task<Result<Guid>> DispatchAsync(Guid runId, CancellationToken ct) =>
        Task.FromResult(queue.TryEnqueue(runId)
            ? Result<Guid>.Success(runId)
            : Result<Guid>.Failure(RetrainingExecutorErrors.DispatchFailed("The retraining queue is full.")));
}
