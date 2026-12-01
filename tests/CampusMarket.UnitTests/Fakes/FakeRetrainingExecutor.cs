using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Fakes;

// Stands in for the in-process queue and the GitHub Actions dispatch.
public sealed class FakeRetrainingExecutor : IRetrainingExecutor
{
    // Returned by Unavailable(); null means a run can be started.
    public Error? UnavailableError { get; set; }

    // When set, DispatchAsync fails with it.
    public Error? DispatchError { get; set; }

    // Called at the start of DispatchAsync, so a test can read the state at that moment or move a clock.
    public Action<Guid>? OnDispatch { get; set; }

    public int UnavailableCount { get; private set; }

    public List<Guid> Dispatched { get; } = new();

    public CancellationToken? LastToken { get; private set; }

    public Error? Unavailable()
    {
        UnavailableCount++;
        return UnavailableError;
    }

    public Task<Result<Guid>> DispatchAsync(Guid runId, CancellationToken ct)
    {
        OnDispatch?.Invoke(runId);
        Dispatched.Add(runId);
        LastToken = ct;
        return Task.FromResult(DispatchError is { } error ? Result<Guid>.Failure(error) : Result<Guid>.Success(runId));
    }
}
