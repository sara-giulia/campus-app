using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.AuditLog.GetAuditLog;

// Pure query: one page of the audit log, newest first, filtered and paged in the database (the table
// only grows). The actor names are read for the actors of this page only (at most MaxPageSize).
public sealed class GetAuditLogHandler(
    IAuditLogRepository auditLog,
    IMemberRepository members)
    : IQueryHandler<GetAuditLogQuery, GetAuditLogResponse>
{
    public async Task<Result<GetAuditLogResponse>> HandleAsync(GetAuditLogQuery query, CancellationToken ct)
    {
        if (query.Page < 1)
            return Result<GetAuditLogResponse>.Failure(
                Error.Validation("AuditLog.InvalidPage", "Page must be at least 1."));
        if (query.PageSize < 1 || query.PageSize > GetAuditLogQuery.MaxPageSize)
            return Result<GetAuditLogResponse>.Failure(
                Error.Validation("AuditLog.InvalidPageSize",
                    $"Page size must be between 1 and {GetAuditLogQuery.MaxPageSize}."));

        AuditAction? action = null;
        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            action = ParseByName<AuditAction>(query.Action);
            if (action is null)
                return Result<GetAuditLogResponse>.Failure(
                    Error.Validation("AuditLog.InvalidAction", $"'{query.Action}' is not a known action."));
        }

        AuditTargetType? targetType = null;
        if (!string.IsNullOrWhiteSpace(query.TargetType))
        {
            targetType = ParseByName<AuditTargetType>(query.TargetType);
            if (targetType is null)
                return Result<GetAuditLogResponse>.Failure(
                    Error.Validation("AuditLog.InvalidTargetType", $"'{query.TargetType}' is not a known target type."));
        }

        if (query.From is { } from && query.To is { } to && from > to)
            return Result<GetAuditLogResponse>.Failure(
                Error.Validation("AuditLog.InvalidRange", "'from' must not be after 'to'."));

        var filter = new AuditLogFilter(action, query.ActorId, targetType, query.TargetId, query.From, query.To);
        var (entries, total) = await auditLog.SearchAsync(filter, query.Page, query.PageSize, ct);

        var names = new Dictionary<Guid, string?>();
        foreach (var actorId in entries.Select(e => e.ActorId).OfType<Guid>().Distinct())
            names[actorId] = (await members.GetByIdAsync(actorId, ct))?.Name;

        var items = entries
            .Select(e => AuditLogItem.From(e, e.ActorId is { } id ? names[id] : null))
            .ToList();
        var totalPages = (total + query.PageSize - 1) / query.PageSize;

        return new GetAuditLogResponse(items, total, query.Page, query.PageSize, totalPages);
    }

    // Matched by name only: Enum.TryParse would also accept numbers ("1"), which are not names.
    private static TEnum? ParseByName<TEnum>(string name) where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>()
            .Cast<TEnum?>()
            .FirstOrDefault(v => string.Equals(v.ToString(), name.Trim(), StringComparison.OrdinalIgnoreCase));
}
