using CampusMarket.Api.Common.Admin;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Domain.Reports;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

// One aggregate query per table: GroupBy(_ => 1) with conditional counts, which Npgsql translates to
// COUNT(*) FILTER (WHERE ...) in a single SELECT. Nothing is loaded into memory except the aggregated rows
// (one per table, one per currency for payments). The queries run one after the other: a DbContext is not
// thread-safe. An empty table gives no group, so every number is then 0.
public sealed class EfDashboardStatsReader(CampusMarketDbContext db) : IDashboardStatsReader
{
    public async Task<DashboardCounts> ReadAsync(
        string period, DateTimeOffset from, DateTimeOffset now, CancellationToken ct)
    {
        var listings = await ReadListingsAsync(from, now, ct);
        var members = await ReadMembersAsync(from, now, ct);
        var reports = await ReadReportsAsync(from, ct);
        var messages = await ReadMessagesAsync(from, ct);
        var trade = await ReadTradeAsync(from, ct);
        var payments = await ReadPaymentsAsync(from, ct);
        var reviews = await ReadReviewsAsync(from, ct);

        return new DashboardCounts(now, listings, members, reports, messages, trade, payments, reviews);
    }

    private async Task<ListingCounts> ReadListingsAsync(DateTimeOffset from, DateTimeOffset now, CancellationToken ct) =>
        await db.Listings
            .GroupBy(_ => 1)
            .Select(g => new ListingCounts(
                g.Count(l => l.Status == ListingStatus.Draft),
                g.Count(l => l.Status == ListingStatus.Active),
                g.Count(l => l.Status == ListingStatus.Reserved),
                g.Count(l => l.Status == ListingStatus.Sold),
                g.Count(l => l.Status == ListingStatus.Hidden),
                g.Count(l => l.Status == ListingStatus.Expired),
                g.Count(l => l.CreatedAt >= from),
                g.Count(l => l.PromotedUntil > now)))
            .SingleOrDefaultAsync(ct)
        ?? new ListingCounts(0, 0, 0, 0, 0, 0, 0, 0);

    private async Task<MemberCounts> ReadMembersAsync(DateTimeOffset from, DateTimeOffset now, CancellationToken ct) =>
        await db.Members
            .GroupBy(_ => 1)
            .Select(g => new MemberCounts(
                g.Count(),
                g.Count(m => m.CreatedAt >= from),
                // Same rule as Member.IsSuspended(now).
                g.Count(m => m.SuspendedAt != null && (m.SuspendedUntil == null || now < m.SuspendedUntil)),
                g.Count(m => m.Role == MemberRole.Admin)))
            .SingleOrDefaultAsync(ct)
        ?? new MemberCounts(0, 0, 0, 0);

    private async Task<ReportCounts> ReadReportsAsync(DateTimeOffset from, CancellationToken ct)
    {
        var listingReports = await db.Reports
            .GroupBy(_ => 1)
            .Select(g => new ReportRow(
                g.Count(r => r.Resolution == ReportResolution.Pending),
                g.Where(r => r.Resolution == ReportResolution.Pending).Select(r => r.ListingId).Distinct().Count(),
                g.Count(r => r.CreatedAt >= from)))
            .SingleOrDefaultAsync(ct)
            ?? ReportRow.Empty;

        var memberReports = await db.MemberReports
            .GroupBy(_ => 1)
            .Select(g => new ReportRow(
                g.Count(r => r.Resolution == ReportResolution.Pending),
                g.Where(r => r.Resolution == ReportResolution.Pending).Select(r => r.ReportedMemberId).Distinct().Count(),
                g.Count(r => r.CreatedAt >= from)))
            .SingleOrDefaultAsync(ct)
            ?? ReportRow.Empty;

        return new ReportCounts(
            listingReports.Pending,
            listingReports.DistinctPending,
            memberReports.Pending,
            memberReports.DistinctPending,
            listingReports.New + memberReports.New);
    }

    private async Task<MessageCounts> ReadMessagesAsync(DateTimeOffset from, CancellationToken ct)
    {
        var messages = await db.Set<Message>()
            .Where(m => m.SentAt >= from)
            .GroupBy(_ => 1)
            .Select(g => new { Sent = g.Count(), Suspicious = g.Count(m => m.IsSuspicious) })
            .SingleOrDefaultAsync(ct);

        var newConversations = await db.Conversations.CountAsync(c => c.CreatedAt >= from, ct);

        return new MessageCounts(messages?.Sent ?? 0, messages?.Suspicious ?? 0, newConversations);
    }

    private async Task<TradeCounts> ReadTradeAsync(DateTimeOffset from, CancellationToken ct)
    {
        var sales = await db.SaleRecords
            .Where(s => s.SoldAt >= from)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Total = g.Sum(s => s.SoldPrice) })
            .SingleOrDefaultAsync(ct);

        var reservations = await db.Set<Reservation>()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Active = g.Count(r => r.Status == ReservationStatus.Active),
                New = g.Count(r => r.CreatedAt >= from)
            })
            .SingleOrDefaultAsync(ct);

        var offers = await db.Offers
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Pending = g.Count(o => o.Status == OfferStatus.Pending),
                New = g.Count(o => o.CreatedAt >= from),
                Accepted = g.Count(o => o.Status == OfferStatus.Accepted && o.RespondedAt >= from)
            })
            .SingleOrDefaultAsync(ct);

        return new TradeCounts(
            sales?.Count ?? 0,
            sales?.Total ?? 0m,
            reservations?.Active ?? 0,
            reservations?.New ?? 0,
            offers?.Pending ?? 0,
            offers?.New ?? 0,
            offers?.Accepted ?? 0);
    }

    // One row per currency (few), only for the payments created or completed in the period.
    private async Task<PaymentCounts> ReadPaymentsAsync(DateTimeOffset from, CancellationToken ct)
    {
        var rows = await db.Payments
            .Where(p => p.CreatedAt >= from || p.CompletedAt >= from)
            .GroupBy(p => p.Currency)
            .Select(g => new
            {
                Currency = g.Key,
                Pending = g.Count(p => p.CreatedAt >= from && p.Status == PaymentStatus.Pending),
                Succeeded = g.Count(p => p.CreatedAt >= from && p.Status == PaymentStatus.Succeeded),
                Failed = g.Count(p => p.CreatedAt >= from && p.Status == PaymentStatus.Failed),
                Collected = g.Where(p => p.Status == PaymentStatus.Succeeded && p.CompletedAt >= from)
                    .Sum(p => p.AmountMinor)
            })
            .ToListAsync(ct);

        return new PaymentCounts(
            rows.Sum(r => r.Pending),
            rows.Sum(r => r.Succeeded),
            rows.Sum(r => r.Failed),
            rows.Where(r => r.Collected > 0)
                .OrderBy(r => r.Currency, StringComparer.Ordinal)
                .Select(r => new CurrencyAmount(r.Currency, r.Collected))
                .ToList());
    }

    private async Task<ReviewCounts> ReadReviewsAsync(DateTimeOffset from, CancellationToken ct)
    {
        var reviews = await db.Reviews
            .Where(r => r.CreatedAt >= from)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Average = g.Average(r => (double)r.Rating) })
            .SingleOrDefaultAsync(ct);

        return reviews is null
            ? new ReviewCounts(0, null)
            : new ReviewCounts(reviews.Count, Math.Round(reviews.Average, 2));
    }

    private sealed record ReportRow(int Pending, int DistinctPending, int New)
    {
        public static readonly ReportRow Empty = new(0, 0, 0);
    }
}
