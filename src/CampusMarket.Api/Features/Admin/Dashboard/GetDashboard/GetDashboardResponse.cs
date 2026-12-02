using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;

// The admin dashboard. From is the start of the period (00:00 UTC), To is the moment of the request and
// GeneratedAt the moment the database numbers were counted (they are cached for a short time). The System
// numbers are since the API started, not per period. No names or emails: ids, counts and sums only.
public sealed record GetDashboardResponse(
    string Period,
    DateTimeOffset From,
    DateTimeOffset To,
    DateTimeOffset GeneratedAt,
    DashboardListings Listings,
    DashboardMembers Members,
    DashboardReports Reports,
    DashboardMessages Messages,
    DashboardTrade Trade,
    DashboardPayments Payments,
    DashboardReviews Reviews,
    DashboardMl Ml,
    DashboardSystem System);

public sealed record DashboardListings(DashboardListingsByStatus ByStatus, int New, int PromotedNow);

public sealed record DashboardListingsByStatus(int Draft, int Active, int Reserved, int Sold, int Hidden, int Expired);

public sealed record DashboardMembers(int Total, int New, int SuspendedNow, int Admins);

public sealed record DashboardReports(
    int PendingListingReports,
    int ReportedListingsPending,
    int PendingMemberReports,
    int ReportedMembersPending,
    int NewInPeriod);

public sealed record DashboardMessages(int Sent, int Suspicious, int NewConversations);

public sealed record DashboardTrade(
    int Sales,
    decimal SalesTotal,
    int ActiveReservations,
    int NewReservations,
    int PendingOffers,
    int NewOffers,
    int AcceptedOffers);

public sealed record DashboardPayments(int Pending, int Succeeded, int Failed, IReadOnlyList<DashboardCollected> Collected);

public sealed record DashboardCollected(string Currency, long AmountMinor);

public sealed record DashboardReviews(int Count, double? AverageRating);

// One entry per model that has an active version; LastRetraining is null when no run was ever requested.
public sealed record DashboardMl(IReadOnlyList<DashboardActiveVersion> ActiveVersions, DashboardRetrainingRun? LastRetraining);

public sealed record DashboardActiveVersion(MlModel Model, int Version, ModelVersionStatus Status, DateTimeOffset? ActivatedAt);

public sealed record DashboardRetrainingRun(
    Guid Id,
    RetrainingRunStatus Status,
    RetrainingStage? Stage,
    int Progress,
    DateTimeOffset RequestedAt,
    DateTimeOffset? FinishedAt);

// ErrorRate = ErrorsSinceStart / RequestsSinceStart (0 when there was no request), errors being 5xx responses.
public sealed record DashboardSystem(
    HealthStatus Health,
    IReadOnlyList<DashboardHealthCheck> Checks,
    long RequestsSinceStart,
    long ErrorsSinceStart,
    double ErrorRate);

public sealed record DashboardHealthCheck(string Name, HealthStatus Status);
