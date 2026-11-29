namespace CampusMarket.Api.Common.Payments;

// Creates a Stripe Checkout session for one paid promotion. Hidden behind an interface so the
// PromoteListing handler (Features/Payments/PromoteListing) can be fully unit-tested with a fake,
// without ever calling Stripe. The real implementation (StripeCheckoutSessionCreator) wraps the
// Stripe SDK and is excluded from the coverage gate.
public interface IStripeCheckoutSessionCreator
{
    Task<StripeCheckoutSessionResult> CreateAsync(
        Guid listingId,
        Guid memberId,
        string listingTitle,
        CancellationToken ct);
}
