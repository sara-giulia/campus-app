using CampusMarket.Api.Domain.AuditLog;

namespace CampusMarket.UnitTests.Fakes;

// Filters, orders and pages like EfAuditLogRepository, and remembers what the handler asked for.
public sealed class FakeAuditLogRepository : IAuditLogRepository
{
    public List<AuditEntry> Items { get; } = new();

    public int SearchCount { get; private set; }

    public AuditLogFilter? LastFilter { get; private set; }

    public int? LastPage { get; private set; }

    public int? LastPageSize { get; private set; }

    public void Add(AuditEntry entry) => Items.Add(entry);

    public Task<(IReadOnlyList<AuditEntry> Items, int TotalCount)> SearchAsync(
        AuditLogFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        SearchCount++;
        LastFilter = filter;
        LastPage = page;
        LastPageSize = pageSize;

        var matching = Items
            .Where(e => filter.Action is null || e.Action == filter.Action)
            .Where(e => filter.ActorId is null || e.ActorId == filter.ActorId)
            .Where(e => filter.TargetType is null || e.TargetType == filter.TargetType)
            .Where(e => string.IsNullOrWhiteSpace(filter.TargetId) || e.TargetId == filter.TargetId.Trim())
            .Where(e => filter.From is null || e.OccurredAt >= filter.From.Value.ToUniversalTime())
            .Where(e => filter.To is null || e.OccurredAt <= filter.To.Value.ToUniversalTime())
            .ToList();

        IReadOnlyList<AuditEntry> pageItems = matching
            .OrderByDescending(e => e.OccurredAt)
            .ThenBy(e => e.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Task.FromResult((pageItems, matching.Count));
    }
}
