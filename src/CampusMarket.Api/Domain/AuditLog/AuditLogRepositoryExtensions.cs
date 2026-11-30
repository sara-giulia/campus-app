using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.AuditLog;

public static class AuditLogRepositoryExtensions
{
    /// <summary>
    /// Adds the entry only when <paramref name="entry"/> is a success. An entry that cannot be built (for
    /// example an empty actor id) is skipped, so the action it describes never fails because of its audit line.
    /// </summary>
    public static void AddIfValid(this IAuditLogRepository auditLog, Result<AuditEntry> entry)
    {
        if (entry.IsSuccess)
            auditLog.Add(entry.Value);
    }
}
