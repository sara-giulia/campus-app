using System.Diagnostics.CodeAnalysis;
using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.Common;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace CampusMarket.Api.Infrastructure.Payments;

// Thin wrapper around EventUtility.ConstructEvent: checks the Stripe-Signature header with the
// configured webhook secret and extracts the Checkout session id + paid state the handler needs.
// Excluded from coverage because it only drives the Stripe SDK; the handler that uses it is
// tested through IStripeWebhookVerifier with a fake.
[ExcludeFromCodeCoverage(Justification = "Thin Stripe SDK wrapper; the webhook handler is tested with a fake IStripeWebhookVerifier.")]
public sealed class StripeWebhookVerifier(IOptions<StripeOptions> options) : IStripeWebhookVerifier
{
    public Result<StripeWebhookEvent> Verify(string payload, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader))
            return Result<StripeWebhookEvent>.Failure(
                Error.Validation("Stripe.SignatureMissing", "Stripe-Signature header is required."));

        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(payload, signatureHeader, options.Value.WebhookSecret);
        }
        catch (StripeException)
        {
            return Result<StripeWebhookEvent>.Failure(
                Error.Validation("Stripe.SignatureInvalid", "Stripe-Signature header is not valid."));
        }

        if (stripeEvent.Data.Object is not Session session)
            return Result<StripeWebhookEvent>.Failure(
                Error.Validation("Stripe.EventUnsupported", "Only Checkout session events are supported."));

        var paid = string.Equals(session.PaymentStatus, "paid", StringComparison.OrdinalIgnoreCase);
        return new StripeWebhookEvent(stripeEvent.Type, session.Id, paid);
    }
}
