using CampusMarket.Api.Features.Payments.ListPayments;
using CampusMarket.Api.Features.Payments.PromoteListing;
using CampusMarket.Api.Features.Payments.StripeWebhook;

namespace CampusMarket.Api.Features.Payments;

public static class PaymentsEndpoints
{
    public static IEndpointRouteBuilder MapPaymentsEndpoints(this IEndpointRouteBuilder app)
    {
        // POST /api/v1/listings/{id}/promote lives on the listings group so the URL stays close to
        // the resource it promotes. PromoteListingEndpoint.Map is called there (ListingsEndpoints).

        // POST /api/v1/payments/stripe/webhook : Stripe sends the webhook here (unauthenticated,
        // signature-verified).
        var payments = app.MapGroup("/payments");
        StripeWebhookEndpoint.Map(payments);

        // GET /api/v1/admin/payments : admin-only list of every payment attempt.
        var admin = app.MapGroup("/admin/payments");
        ListPaymentsEndpoint.Map(admin);

        return app;
    }
}
