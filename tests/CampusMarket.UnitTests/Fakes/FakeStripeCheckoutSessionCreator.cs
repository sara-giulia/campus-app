using CampusMarket.Api.Common.Payments;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeStripeCheckoutSessionCreator : IStripeCheckoutSessionCreator
{
    public StripeCheckoutSessionResult Result { get; set; } =
        new("cs_test_123", "https://checkout.stripe.com/pay/cs_test_123");

    public int CallCount { get; private set; }

    public Guid LastListingId { get; private set; }
    public Guid LastMemberId { get; private set; }
    public string LastListingTitle { get; private set; } = string.Empty;

    public Task<StripeCheckoutSessionResult> CreateAsync(
        Guid listingId, Guid memberId, string listingTitle, CancellationToken ct)
    {
        CallCount++;
        LastListingId = listingId;
        LastMemberId = memberId;
        LastListingTitle = listingTitle;
        return Task.FromResult(Result);
    }
}
