using System.Globalization;
using CampusMarket.Api.Domain.Payments;

namespace CampusMarket.Api.Features.Payments;

// The Details of the payment audit entries: the listing and the amount, never the Stripe session id,
// the webhook payload or the signature (the card data never reaches the API at all).
public static class PaymentAudit
{
    public static string Details(Payment payment, string? extra = null)
    {
        var details = string.Create(
            CultureInfo.InvariantCulture,
            $"listing={payment.ListingId}; amountMinor={payment.AmountMinor}; currency={payment.Currency}");
        return extra is null ? details : $"{details}; {extra}";
    }
}
