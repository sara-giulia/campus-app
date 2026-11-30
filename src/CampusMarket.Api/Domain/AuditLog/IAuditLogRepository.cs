namespace CampusMarket.Api.Domain.AuditLog;

// Append-only on purpose: there is no Update and no Delete. Entries are kept forever (no retention in v1).
public interface IAuditLogRepository
{
    /// <summary>
    /// Adds an entry; it is saved by the next CommitAsync, together with the change it describes.
    /// </summary>
    void Add(AuditEntry entry);

    /// <summary>
    /// Returns one page of the entries that match <paramref name="filter"/>, newest first (then by Id),
    /// and how many entries match in total. Filtering and paging run in the database.
    /// <paramref name="page"/> starts at 1.
    /// </summary>
    Task<(IReadOnlyList<AuditEntry> Items, int TotalCount)> SearchAsync(
        AuditLogFilter filter, int page, int pageSize, CancellationToken ct = default);
}
