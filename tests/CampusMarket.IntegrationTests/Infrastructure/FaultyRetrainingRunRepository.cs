using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.Persistence;

namespace CampusMarket.IntegrationTests.Infrastructure;

// EfRetrainingRunRepository with the faults the retraining tests need, set on a shared RetrainingRunFaults:
//  - HideOpenRun: GetOpenAsync answers null, as when another Admin's run is saved right after this check (the race
//    that only the partial unique index can catch);
//  - FailGetOpen / FailGetById: the call throws InvalidOperationException("Database unreachable."), as when the
//    database cannot be reached;
//  - GetOpenCalls counts the GetOpenAsync calls (the watchdog makes one per tick).
public sealed class FaultyRetrainingRunRepository(CampusMarketDbContext db, RetrainingRunFaults faults) : IRetrainingRunRepository
{
    private readonly EfRetrainingRunRepository _inner = new(db);

    public void Add(RetrainingRun run) => _inner.Add(run);

    public Task<RetrainingRun?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        faults.FailGetById ? throw RetrainingRunFaults.Unreachable() : _inner.GetByIdAsync(id, ct);

    public async Task<RetrainingRun?> GetOpenAsync(CancellationToken ct = default)
    {
        faults.CountGetOpen();
        if (faults.FailGetOpen)
            throw RetrainingRunFaults.Unreachable();
        var open = await _inner.GetOpenAsync(ct);
        return faults.HideOpenRun ? null : open;
    }

    public Task<(IReadOnlyList<RetrainingRun> Items, int TotalCount)> GetPageAsync(
        int page, int pageSize, CancellationToken ct = default) => _inner.GetPageAsync(page, pageSize, ct);
}

// The switches of FaultyRetrainingRunRepository (one instance per host copy, a singleton).
public sealed class RetrainingRunFaults
{
    public const string UnreachableMessage = "Database unreachable.";

    private int _getOpenCalls;

    public bool HideOpenRun { get; set; }
    public bool FailGetOpen { get; set; }
    public bool FailGetById { get; set; }

    public int GetOpenCalls => Volatile.Read(ref _getOpenCalls);

    internal void CountGetOpen() => Interlocked.Increment(ref _getOpenCalls);

    internal static InvalidOperationException Unreachable() => new(UnreachableMessage);
}
