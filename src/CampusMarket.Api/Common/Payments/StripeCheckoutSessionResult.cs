namespace CampusMarket.Api.Common.Payments;

// What the API gives the frontend after creating a Stripe Checkout session: the Stripe session id
// (saved on the Payment row, used by the webhook to find it back) and the Checkout URL the browser
// is redirected to.
public sealed record StripeCheckoutSessionResult(string SessionId, string Url);
