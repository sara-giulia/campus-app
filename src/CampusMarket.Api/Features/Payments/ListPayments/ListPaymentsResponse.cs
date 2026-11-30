using CampusMarket.Api.Domain.Payments;

namespace CampusMarket.Api.Features.Payments.ListPayments;

public sealed record ListPaymentsResponse(IReadOnlyList<ListPaymentsItem> Items, int Count);

public sealed record ListPaymentsItem(
    Guid Id,
    Guid ListingId,
    Guid MemberId,
    string SessionId,
    long AmountMinor,
    string Currency,
    PaymentStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt)
{
    public static ListPaymentsItem From(Payment payment) => new(
        payment.Id,
        payment.ListingId,
        payment.MemberId,
        payment.SessionId,
        payment.AmountMinor,
        payment.Currency,
        payment.Status,
        payment.CreatedAt,
        payment.CompletedAt);
}
