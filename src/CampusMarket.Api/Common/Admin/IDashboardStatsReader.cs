namespace CampusMarket.Api.Common.Admin;

// The raw numbers of the admin dashboard (GET /api/v1/admin/dashboard), counted in the database.
// The implementation (Infrastructure/Persistence/EfDashboardStatsReader) runs one aggregate query per table;
// CachedDashboardStatsReader keeps the result for a short time, per period.
public interface IDashboardStatsReader
{
    /// <summary>
    /// Counts everything the dashboard shows. "New" numbers count rows created at or after <paramref name="from"/>;
    /// "now" numbers (statuses, suspensions, pending items, promotions) are compared with <paramref name="now"/>.
    /// <paramref name="period"/> is the period name the window was built from (today, 7d, 30d), used as cache key.
    /// </summary>
    Task<DashboardCounts> ReadAsync(string period, DateTimeOffset from, DateTimeOffset now, CancellationToken ct);
}
