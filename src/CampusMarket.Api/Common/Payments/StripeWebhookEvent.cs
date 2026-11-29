namespace CampusMarket.Api.Common.Payments;

// What the webhook handler needs from a Stripe event: the Checkout session id (maps to a Payment
// row) and whether Stripe marked it as paid. Every other field of the Stripe event is ignored.
public sealed record StripeWebhookEvent(string EventType, string SessionId, bool IsPaid);
