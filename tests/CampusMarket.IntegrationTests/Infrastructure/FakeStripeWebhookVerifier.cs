using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Integration-test stand-in for the real Stripe signature verifier. The payload is JSON with
// { "sessionId": "...", "eventType": "...", "isPaid": true|false }, so a test can craft the event
// directly, without having to produce a Stripe signature. The signature header still has to be
// present and start with "t=" to mimic what Stripe sends: an empty header fails the check, as it
// does in production. The real Stripe SDK wrapper remains the one registered in Production.
public sealed class FakeStripeWebhookVerifier : IStripeWebhookVerifier
{
    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions =
        new(System.Text.Json.JsonSerializerDefaults.Web);

    public int CallCount { get; private set; }

    public Result<StripeWebhookEvent> Verify(string payload, string? signatureHeader)
    {
        CallCount++;
        if (string.IsNullOrWhiteSpace(signatureHeader))
            return Result<StripeWebhookEvent>.Failure(
                Error.Validation("Stripe.SignatureMissing", "Stripe-Signature header is required."));
        if (!signatureHeader.StartsWith("t=", StringComparison.Ordinal))
            return Result<StripeWebhookEvent>.Failure(
                Error.Validation("Stripe.SignatureInvalid", "Stripe-Signature header is not valid."));

        FakeStripeEvent? parsed;
        try
        {
            parsed = System.Text.Json.JsonSerializer.Deserialize<FakeStripeEvent>(payload, JsonOptions);
        }
        catch (System.Text.Json.JsonException)
        {
            return Result<StripeWebhookEvent>.Failure(
                Error.Validation("Stripe.SignatureInvalid", "Stripe-Signature header is not valid."));
        }

        if (parsed is null || string.IsNullOrEmpty(parsed.SessionId) || string.IsNullOrEmpty(parsed.EventType))
            return Result<StripeWebhookEvent>.Failure(
                Error.Validation("Stripe.EventUnsupported", "Only Checkout session events are supported."));

        return new StripeWebhookEvent(parsed.EventType, parsed.SessionId, parsed.IsPaid);
    }

    private sealed record FakeStripeEvent(string? EventType, string? SessionId, bool IsPaid);
}
