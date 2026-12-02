using CampusMarket.Api.Common.Admin;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Observability;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;

// Pure query: the numbers of the admin dashboard. The period is a window in UTC, like the listing statistics:
// "today" starts at 00:00 UTC today, 7d and 30d are the last 7 and 30 calendar days including today.
// The database numbers come from IDashboardStatsReader (cached per period); the ML versions, the health checks
// and the request totals are read on every call.
public sealed class GetDashboardHandler(
    IDashboardStatsReader stats,
    IModelVersionRepository modelVersions,
    IRetrainingRunRepository retrainingRuns,
    IRequestMetricsSummary requestMetrics,
    HealthCheckService healthChecks,
    TimeProvider timeProvider)
    : IQueryHandler<GetDashboardQuery, GetDashboardResponse>
{
    // The number of calendar days (today included) of each period.
    private static readonly Dictionary<string, int> PeriodDays = new(StringComparer.Ordinal)
    {
        [GetDashboardQuery.Today] = 1,
        [GetDashboardQuery.SevenDays] = 7,
        [GetDashboardQuery.ThirtyDays] = 30
    };

    public async Task<Result<GetDashboardResponse>> HandleAsync(GetDashboardQuery query, CancellationToken ct)
    {
        var period = string.IsNullOrEmpty(query.Period) ? GetDashboardQuery.DefaultPeriod : query.Period;
        if (!PeriodDays.TryGetValue(period, out var days))
            return Result<GetDashboardResponse>.Failure(DashboardErrors.InvalidPeriod(period, PeriodDays.Keys));

        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var from = new DateTimeOffset(today.AddDays(1 - days).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        var counts = await stats.ReadAsync(period, from, now, ct);
        var ml = await ReadMlAsync(ct);
        var system = await ReadSystemAsync(ct);

        return new GetDashboardResponse(
            period, from, now, counts.GeneratedAt,
            MapListings(counts.Listings),
            new DashboardMembers(counts.Members.Total, counts.Members.New, counts.Members.SuspendedNow, counts.Members.Admins),
            new DashboardReports(
                counts.Reports.PendingListingReports, counts.Reports.ReportedListingsPending,
                counts.Reports.PendingMemberReports, counts.Reports.ReportedMembersPending, counts.Reports.NewInPeriod),
            new DashboardMessages(counts.Messages.Sent, counts.Messages.Suspicious, counts.Messages.NewConversations),
            new DashboardTrade(
                counts.Trade.Sales, counts.Trade.SalesTotal, counts.Trade.ActiveReservations, counts.Trade.NewReservations,
                counts.Trade.PendingOffers, counts.Trade.NewOffers, counts.Trade.AcceptedOffers),
            new DashboardPayments(
                counts.Payments.Pending, counts.Payments.Succeeded, counts.Payments.Failed,
                counts.Payments.Collected.Select(c => new DashboardCollected(c.Currency, c.AmountMinor)).ToList()),
            new DashboardReviews(counts.Reviews.Count, counts.Reviews.AverageRating),
            ml,
            system);
    }

    private static DashboardListings MapListings(ListingCounts listings) => new(
        new DashboardListingsByStatus(
            listings.Draft, listings.Active, listings.Reserved, listings.Sold, listings.Hidden, listings.Expired),
        listings.New,
        listings.PromotedNow);

    private async Task<DashboardMl> ReadMlAsync(CancellationToken ct)
    {
        var activeVersions = new List<DashboardActiveVersion>();
        foreach (var model in Enum.GetValues<MlModel>())
        {
            var active = await modelVersions.GetActiveAsync(model, ct);
            if (active is not null)
                activeVersions.Add(new DashboardActiveVersion(active.Model, active.Version, active.Status, active.ActivatedAt));
        }

        var (runs, _) = await retrainingRuns.GetPageAsync(1, 1, ct);
        var last = runs.Count == 0 ? null : runs[0];
        var lastRetraining = last is null
            ? null
            : new DashboardRetrainingRun(last.Id, last.Status, last.Stage, last.Progress, last.RequestedAt, last.FinishedAt);

        return new DashboardMl(activeVersions, lastRetraining);
    }

    private async Task<DashboardSystem> ReadSystemAsync(CancellationToken ct)
    {
        var report = await healthChecks.CheckHealthAsync(ct);
        var checks = report.Entries
            .OrderBy(e => e.Key, StringComparer.Ordinal)
            .Select(e => new DashboardHealthCheck(e.Key, e.Value.Status))
            .ToList();

        var totals = requestMetrics.Read();
        var errorRate = totals.TotalRequests == 0
            ? 0d
            : Math.Round((double)totals.TotalErrors / totals.TotalRequests, 4);

        return new DashboardSystem(report.Status, checks, totals.TotalRequests, totals.TotalErrors, errorRate);
    }
}
