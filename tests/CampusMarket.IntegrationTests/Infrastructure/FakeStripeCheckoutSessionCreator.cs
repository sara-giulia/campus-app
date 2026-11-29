using CampusMarket.Api.Common.Payments;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Integration-test stand-in for the real Stripe SDK wrapper: returns a configured session id and URL
// so the PromoteListing flow can be tested end to end without a real Stripe account. A new session id
// is generated on each call so parallel tests do not collide on the unique index on Payment.SessionId.
public sealed class FakeStripeCheckoutSessionCreator : IStripeCheckoutSessionCreator
{
    public string UrlPrefix { get; set; } = "https://checkout.stripe.test/pay/";
    public int CallCount { get; private set; }

    public Task<StripeCheckoutSessionResult> CreateAsync(
        Guid listingId, Guid memberId, string listingTitle, CancellationToken ct)
    {
        CallCount++;
        var sessionId = $"cs_test_{Guid.NewGuid():N}";
        return Task.FromResult(new StripeCheckoutSessionResult(sessionId, UrlPrefix + sessionId));
    }
}
