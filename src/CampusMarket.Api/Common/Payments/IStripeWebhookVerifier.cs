using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Common.Payments;

// Verifies the Stripe-Signature header of a webhook request and returns the event the handler needs.
// Hidden behind an interface so the StripeWebhook handler can be fully unit-tested without calling
// Stripe's signature library. The real implementation (StripeWebhookVerifier) wraps the Stripe SDK.
public interface IStripeWebhookVerifier
{
    // Returns the parsed event on success, or a Validation error when the signature is missing or
    // does not match the configured webhook secret.
    Result<StripeWebhookEvent> Verify(string payload, string? signatureHeader);
}
