using CampusMarket.Api.Domain.AuditLog;

namespace CampusMarket.Api.Features.AuditLog.GetAuditLog;

public sealed record GetAuditLogResponse(
    IReadOnlyList<AuditLogItem> Items, int TotalCount, int Page, int PageSize, int TotalPages);

// ActorName is the member's current name; null for the System or when the member was deleted.
public sealed record AuditLogItem(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid? ActorId,
    string? ActorName,
    AuditActorRole ActorRole,
    AuditAction Action,
    AuditTargetType TargetType,
    string TargetId,
    string? Details)
{
    public static AuditLogItem From(AuditEntry entry, string? actorName) => new(
        entry.Id,
        entry.OccurredAt,
        entry.ActorId,
        actorName,
        entry.ActorRole,
        entry.Action,
        entry.TargetType,
        entry.TargetId,
        entry.Details);
}
