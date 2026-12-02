using CampusMarket.Api.Common.Admin;

namespace CampusMarket.UnitTests.Fakes;

// Returns the counts set by the test and remembers every call (period, from, now).
public sealed class FakeDashboardStatsReader : IDashboardStatsReader
{
    public DashboardCounts Counts { get; set; } = new(
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new ListingCounts(0, 0, 0, 0, 0, 0, 0, 0),
        new MemberCounts(0, 0, 0, 0),
        new ReportCounts(0, 0, 0, 0, 0),
        new MessageCounts(0, 0, 0),
        new TradeCounts(0, 0m, 0, 0, 0, 0, 0),
        new PaymentCounts(0, 0, 0, []),
        new ReviewCounts(0, null));

    public List<(string Period, DateTimeOffset From, DateTimeOffset Now)> Calls { get; } = new();

    public Task<DashboardCounts> ReadAsync(string period, DateTimeOffset from, DateTimeOffset now, CancellationToken ct)
    {
        Calls.Add((period, from, now));
        return Task.FromResult(Counts);
    }
}
