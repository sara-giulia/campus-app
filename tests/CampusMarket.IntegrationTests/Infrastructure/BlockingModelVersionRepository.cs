using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.Persistence;

namespace CampusMarket.IntegrationTests.Infrastructure;

// EfModelVersionRepository with two hooks for the retraining tests, both off until the test turns them on after
// the host started (ModelVersionStartup also reads the versions):
//  - Block: GetActiveAsync (only the RetrainingRunner calls it, right after the run became Running) waits until the
//    test calls Release or Throw; the host's stop cancels the wait (the run then becomes Interrupted).
//  - ThrowFrom: GetByModelAsync throws the exception from that call on, counted from ThrowFrom (the start handler
//    makes calls 1 and 2, the runner the next ones while the run is still Queued).
public sealed class BlockingModelVersionRepository(CampusMarketDbContext db, RetrainingProbe probe) : IModelVersionRepository
{
    private readonly EfModelVersionRepository _inner = new(db);

    public void Add(ModelVersion version) => _inner.Add(version);

    public Task<ModelVersion?> GetByIdAsync(Guid id, CancellationToken ct = default) => _inner.GetByIdAsync(id, ct);

    public async Task<ModelVersion?> GetActiveAsync(MlModel model, CancellationToken ct = default)
    {
        await probe.WaitIfBlockedAsync(ct);
        return await _inner.GetActiveAsync(model, ct);
    }

    public Task<IReadOnlyList<ModelVersion>> GetByModelAsync(MlModel model, CancellationToken ct = default)
    {
        probe.ThrowIfDue();
        return _inner.GetByModelAsync(model, ct);
    }
}

// What the test controls in BlockingModelVersionRepository (one instance per host copy, a singleton).
public sealed class RetrainingProbe
{
    private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _blocking;
    private int _getByModelCalls;
    private int _throwFrom = int.MaxValue;
    private Exception? _exception;

    // Completes when the runner is waiting in GetActiveAsync (the run is Running).
    public Task Reached => _reached.Task;

    public void Block() => _blocking = true;

    public void Release() => _released.TrySetResult();

    public void Throw(Exception exception) => _released.TrySetException(exception);

    // Counts the GetByModelAsync calls made from now on; the call number `call` and the later ones throw.
    public void ThrowFrom(int call, Exception exception)
    {
        _exception = exception;
        Interlocked.Exchange(ref _getByModelCalls, 0);
        _throwFrom = call;
    }

    internal async Task WaitIfBlockedAsync(CancellationToken ct)
    {
        if (!_blocking)
            return;

        _reached.TrySetResult();
        await _released.Task.WaitAsync(ct);
    }

    internal void ThrowIfDue()
    {
        if (Interlocked.Increment(ref _getByModelCalls) >= _throwFrom)
            throw _exception!;
    }
}
