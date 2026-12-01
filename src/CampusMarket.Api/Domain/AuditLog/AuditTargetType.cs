namespace CampusMarket.Api.Domain.AuditLog;

// The kind of thing the action was done on. Stored by name (string).
public enum AuditTargetType
{
    Listing,
    Member,
    Category,
    PickupPoint,
    Payment,
    ModelVersion,
    RetrainingRun
}
