using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfRetrainingRunRepository(CampusMarketDbContext db) : IRetrainingRunRepository
{
    public void Add(RetrainingRun run) => db.RetrainingRuns.Add(run);

    public Task<RetrainingRun?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.RetrainingRuns.FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<RetrainingRun?> GetOpenAsync(CancellationToken ct = default) =>
        db.RetrainingRuns
            .Where(r => r.Status == RetrainingRunStatus.Queued || r.Status == RetrainingRunStatus.Running)
            .OrderByDescending(r => r.RequestedAt)
            .FirstOrDefaultAsync(ct);

    public async Task<(IReadOnlyList<RetrainingRun> Items, int TotalCount)> GetPageAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        var total = await db.RetrainingRuns.CountAsync(ct);
        var items = await db.RetrainingRuns.AsNoTracking()
            .OrderByDescending(r => r.RequestedAt)
            .ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }
}
