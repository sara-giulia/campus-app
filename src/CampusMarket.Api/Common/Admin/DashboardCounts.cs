namespace CampusMarket.Api.Common.Admin;

// The numbers of the admin dashboard, as IDashboardStatsReader counted them at GeneratedAt.
// No names or emails: only counts and sums.
public sealed record DashboardCounts(
    DateTimeOffset GeneratedAt,
    ListingCounts Listings,
    MemberCounts Members,
    ReportCounts Reports,
    MessageCounts Messages,
    TradeCounts Trade,
    PaymentCounts Payments,
    ReviewCounts Reviews);

// Listings now per status (Draft included), created in the period, promoted now (PromotedUntil > now).
public sealed record ListingCounts(
    int Draft, int Active, int Reserved, int Sold, int Hidden, int Expired, int New, int PromotedNow);

// Members in total, created in the period, suspended now (same rule as Member.IsSuspended), with the Admin role.
public sealed record MemberCounts(int Total, int New, int SuspendedNow, int Admins);

// Pending listing reports and how many listings they are about; the same for member reports;
// reports of both kinds created in the period.
public sealed record ReportCounts(
    int PendingListingReports,
    int ReportedListingsPending,
    int PendingMemberReports,
    int ReportedMembersPending,
    int NewInPeriod);

// Messages sent in the period and how many of them were marked suspicious; conversations started in the period.
public sealed record MessageCounts(int Sent, int Suspicious, int NewConversations);

// Sales in the period (count and sum of the sold prices), reservations active now and created in the period,
// offers pending now, created in the period and accepted in the period.
public sealed record TradeCounts(
    int Sales,
    decimal SalesTotal,
    int ActiveReservations,
    int NewReservations,
    int PendingOffers,
    int NewOffers,
    int AcceptedOffers);

// Payments created in the period per status, and the money collected in the period (Succeeded payments
// completed in the period), per currency, in minor units.
public sealed record PaymentCounts(int Pending, int Succeeded, int Failed, IReadOnlyList<CurrencyAmount> Collected);

public sealed record CurrencyAmount(string Currency, long AmountMinor);

// Reviews written in the period and their average rating (null when there is none).
public sealed record ReviewCounts(int Count, double? AverageRating);
