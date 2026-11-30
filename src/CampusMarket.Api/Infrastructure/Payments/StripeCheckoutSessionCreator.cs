using System.Diagnostics.CodeAnalysis;
using CampusMarket.Api.Common.Payments;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace CampusMarket.Api.Infrastructure.Payments;

// Thin wrapper around the Stripe SDK: a Checkout session is created in Stripe's test mode and its
// id + URL are returned so the PromoteListing handler can save them on the Payment row and
// redirect the browser. Excluded from coverage because it only calls the SDK; the handler that
// uses it is tested through IStripeCheckoutSessionCreator with a fake.
[ExcludeFromCodeCoverage(Justification = "Thin Stripe SDK wrapper; the PromoteListing handler is tested with a fake IStripeCheckoutSessionCreator.")]
public sealed class StripeCheckoutSessionCreator(IOptions<StripeOptions> options) : IStripeCheckoutSessionCreator
{
    public async Task<StripeCheckoutSessionResult> CreateAsync(
        Guid listingId,
        Guid memberId,
        string listingTitle,
        CancellationToken ct)
    {
        var stripe = options.Value;
        var service = new SessionService(new StripeClient(stripe.SecretKey));
        var createOptions = new SessionCreateOptions
        {
            Mode = "payment",
            SuccessUrl = stripe.SuccessUrl,
            CancelUrl = stripe.CancelUrl,
            ClientReferenceId = listingId.ToString(),
            Metadata = new Dictionary<string, string>
            {
                ["listingId"] = listingId.ToString(),
                ["memberId"] = memberId.ToString()
            },
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = stripe.Currency,
                        UnitAmount = stripe.PromotionAmountMinor,
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"Promovare {stripe.PromotionDays} zile",
                            Description = listingTitle
                        }
                    }
                }
            ]
        };

        var session = await service.CreateAsync(createOptions, cancellationToken: ct);
        return new StripeCheckoutSessionResult(session.Id, session.Url);
    }
}
