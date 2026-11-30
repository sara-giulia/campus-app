using CampusMarket.Api.Domain.AuditLog;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfAuditLogRepository(CampusMarketDbContext db) : IAuditLogRepository
{
    public void Add(AuditEntry entry) => db.AuditEntries.Add(entry);

    public async Task<(IReadOnlyList<AuditEntry> Items, int TotalCount)> SearchAsync(
        AuditLogFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        var query = db.AuditEntries.AsNoTracking();

        if (filter.Action is { } action)
            query = query.Where(e => e.Action == action);
        if (filter.ActorId is { } actorId)
            query = query.Where(e => e.ActorId == actorId);
        if (filter.TargetType is { } targetType)
            query = query.Where(e => e.TargetType == targetType);
        if (!string.IsNullOrWhiteSpace(filter.TargetId))
        {
            var targetId = filter.TargetId.Trim();
            query = query.Where(e => e.TargetId == targetId);
        }
        // Npgsql writes only UTC DateTimeOffset values to timestamptz.
        if (filter.From is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            query = query.Where(e => e.OccurredAt >= fromUtc);
        }
        if (filter.To is { } to)
        {
            var toUtc = to.ToUniversalTime();
            query = query.Where(e => e.OccurredAt <= toUtc);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.OccurredAt)
            .ThenBy(e => e.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
