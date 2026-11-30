namespace CampusMarket.Api.Features.AuditLog.GetAuditLog;

/// <summary>
/// The query string of GET /api/v1/admin/audit-log. Every field is optional.
/// </summary>
public sealed record GetAuditLogRequest(
    int? Page,
    int? PageSize,
    string? Action,
    Guid? ActorId,
    string? TargetType,
    string? TargetId,
    DateTimeOffset? From,
    DateTimeOffset? To);
