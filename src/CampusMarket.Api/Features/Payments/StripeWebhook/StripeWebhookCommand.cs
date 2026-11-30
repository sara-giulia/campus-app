using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Payments.StripeWebhook;

// The endpoint reads the raw request body and the Stripe-Signature header and passes them to the
// handler, which verifies the signature and applies the promotion. The body stays raw: the Stripe
// SDK hashes it byte-by-byte to check the signature.
public sealed record StripeWebhookCommand(string Payload, string? SignatureHeader) : ICommand<int>;
