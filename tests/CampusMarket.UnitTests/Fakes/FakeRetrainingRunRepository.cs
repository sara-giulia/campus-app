using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Fakes;

// Orders and pages like EfRetrainingRunRepository (newest request first, then Id) and remembers what was asked.
public sealed class FakeRetrainingRunRepository : IRetrainingRunRepository
{
    public List<RetrainingRun> Items { get; } = new();

    public int AddCount { get; private set; }

    public int GetOpenCount { get; private set; }

    public int PageCount { get; private set; }

    public int? LastPage { get; private set; }

    public int? LastPageSize { get; private set; }

    public void Add(RetrainingRun run)
    {
        Items.Add(run);
        AddCount++;
    }

    public Task<RetrainingRun?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(r => r.Id == id));

    public Task<RetrainingRun?> GetOpenAsync(CancellationToken ct = default)
    {
        GetOpenCount++;
        return Task.FromResult(Items.FirstOrDefault(r => r.IsOpen));
    }

    public Task<(IReadOnlyList<RetrainingRun> Items, int TotalCount)> GetPageAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        PageCount++;
        LastPage = page;
        LastPageSize = pageSize;

        IReadOnlyList<RetrainingRun> pageItems = Items
            .OrderByDescending(r => r.RequestedAt)
            .ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Task.FromResult((pageItems, Items.Count));
    }
}
