namespace CampusMarket.Api.Domain.AuditLog;

// Every field is optional (null = no filter on it). From and To are inclusive.
public sealed record AuditLogFilter(
    AuditAction? Action = null,
    Guid? ActorId = null,
    AuditTargetType? TargetType = null,
    string? TargetId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null);
