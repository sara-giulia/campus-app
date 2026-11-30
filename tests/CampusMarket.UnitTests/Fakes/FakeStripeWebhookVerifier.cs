using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeStripeWebhookVerifier : IStripeWebhookVerifier
{
    public Result<StripeWebhookEvent> Result { get; set; } =
        Result<StripeWebhookEvent>.Success(
            new StripeWebhookEvent("checkout.session.completed", "cs_test_123", true));

    public int CallCount { get; private set; }

    public string LastPayload { get; private set; } = string.Empty;
    public string? LastSignature { get; private set; }

    public Result<StripeWebhookEvent> Verify(string payload, string? signatureHeader)
    {
        CallCount++;
        LastPayload = payload;
        LastSignature = signatureHeader;
        return Result;
    }
}
