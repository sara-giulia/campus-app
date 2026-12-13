using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// Ml:Retraining:Enabled is false: every start is a 503.
public sealed class DisabledRetrainingExecutor : IRetrainingExecutor
{
    public Error? Unavailable() =>
        RetrainingExecutorErrors.Disabled("Retraining is switched off on this server (Ml:Retraining:Enabled).");

    public Task<Result<Guid>> DispatchAsync(Guid runId, CancellationToken ct) =>
        Task.FromResult(Result<Guid>.Failure(Unavailable()!));
}
