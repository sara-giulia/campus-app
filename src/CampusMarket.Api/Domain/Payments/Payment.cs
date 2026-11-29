using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.Payments;

// One payment attempt for the paid "Promovează 7 zile" feature. A seller who starts the flow creates
// a Pending row with the Stripe Checkout session id; the webhook (checkout.session.completed with
// payment_status == "paid") flips it to Succeeded and promotes the listing. Failed covers every
// terminal non-paid outcome the webhook reports. The row is kept for the admin payments page.
public sealed class Payment
{
    public const int MaxSessionIdLength = 200;
    public const int MaxCurrencyLength = 3;

    public Guid Id { get; private set; }
    public Guid ListingId { get; private set; }
    public Guid MemberId { get; private set; }
    // The Stripe Checkout session id ("cs_test_..."), unique: the webhook finds the payment by it.
    // Stryker disable once String : Create always sets SessionId, so the default value is never observable
    public string SessionId { get; private set; } = string.Empty;
    // Amount in minor units (cents for RON/EUR/USD), as Stripe reports it.
    public long AmountMinor { get; private set; }
    // ISO 4217, lower case (as Stripe returns it), e.g. "ron".
    // Stryker disable once String : Create always sets Currency, so the default value is never observable
    public string Currency { get; private set; } = string.Empty;
    public PaymentStatus Status { get; private set; } = PaymentStatus.Pending;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    private Payment() { }

    public static Result<Payment> Create(
        Guid listingId,
        Guid memberId,
        string sessionId,
        long amountMinor,
        string currency,
        DateTimeOffset createdAt)
    {
        if (listingId == Guid.Empty)
            return Result<Payment>.Failure(
                Error.Validation("Payment.ListingEmpty", "Listing id must not be empty."));
        if (memberId == Guid.Empty)
            return Result<Payment>.Failure(
                Error.Validation("Payment.MemberEmpty", "Member id must not be empty."));
        if (string.IsNullOrWhiteSpace(sessionId))
            return Result<Payment>.Failure(
                Error.Validation("Payment.SessionEmpty", "Session id must not be empty."));
        if (sessionId.Trim().Length > MaxSessionIdLength)
            return Result<Payment>.Failure(
                Error.Validation("Payment.SessionTooLong", $"Session id must have at most {MaxSessionIdLength} characters."));
        if (amountMinor <= 0)
            return Result<Payment>.Failure(
                Error.Validation("Payment.AmountInvalid", "Amount must be greater than zero."));
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != MaxCurrencyLength)
            return Result<Payment>.Failure(
                Error.Validation("Payment.CurrencyInvalid", $"Currency must be a {MaxCurrencyLength}-letter ISO code."));

        return new Payment
        {
            Id = Guid.NewGuid(),
            ListingId = listingId,
            MemberId = memberId,
            SessionId = sessionId.Trim(),
            AmountMinor = amountMinor,
            Currency = currency.Trim().ToLowerInvariant(),
            Status = PaymentStatus.Pending,
            CreatedAt = createdAt
        };
    }

    // The webhook marks the payment as paid: idempotent (a second call does nothing, so a replayed
    // webhook never double-promotes). Returns true the first time, false afterwards.
    public bool MarkSucceeded(DateTimeOffset completedAt)
    {
        if (Status != PaymentStatus.Pending)
            return false;

        Status = PaymentStatus.Succeeded;
        CompletedAt = completedAt;
        return true;
    }

    // The webhook reports an unpaid outcome (checkout.session.expired, payment_status != "paid"):
    // also idempotent.
    public bool MarkFailed(DateTimeOffset completedAt)
    {
        if (Status != PaymentStatus.Pending)
            return false;

        Status = PaymentStatus.Failed;
        CompletedAt = completedAt;
        return true;
    }
}
