using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Payments;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.Payments.PromoteListing;

// Entry point of the "Promovează 7 zile" flow: creates a Stripe Checkout session in test mode and
// a Pending Payment row that the webhook will later flip to Succeeded. Only the seller of an
// Active listing can start the flow; a draft, expired, sold, reserved or hidden listing is refused
// by Listing.Promote at webhook time anyway, but refusing it here spares the seller a wasted
// Checkout page. Nothing is charged until the user completes the Stripe Checkout; this handler
// never touches money itself.
public sealed class PromoteListingHandler(
    IListingRepository listings,
    IPaymentRepository payments,
    IStripeCheckoutSessionCreator stripe,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IOptions<StripeOptions> stripeOptions)
    : ICommandHandler<PromoteListingCommand, StripeCheckoutSessionResult>
{
    public async Task<Result<StripeCheckoutSessionResult>> HandleAsync(
        PromoteListingCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(stripeOptions.Value.SecretKey))
            return Result<StripeCheckoutSessionResult>.Failure(
                Error.Validation("Payment.StripeNotConfigured",
                    "Stripe is not configured on this environment."));

        var listing = await listings.GetByIdAsync(command.ListingId, ct);
        if (listing is null)
            return Result<StripeCheckoutSessionResult>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{command.ListingId}' was not found."));

        if (listing.SellerId != command.RequesterId)
            return Result<StripeCheckoutSessionResult>.Failure(
                Error.Forbidden("Listing.NotOwner", "Only the seller can promote this listing."));

        if (listing.Status != ListingStatus.Active)
            return Result<StripeCheckoutSessionResult>.Failure(
                Error.Validation("Listing.NotActive", "Only an active listing can be promoted."));

        var session = await stripe.CreateAsync(listing.Id, listing.SellerId, listing.Title, ct);

        var now = timeProvider.GetUtcNow();
        var payment = Payment.Create(
            listing.Id,
            listing.SellerId,
            session.SessionId,
            stripeOptions.Value.PromotionAmountMinor,
            stripeOptions.Value.Currency,
            now);

        if (payment.IsFailure)
            return Result<StripeCheckoutSessionResult>.Failure(payment.Error);

        await payments.AddAsync(payment.Value, ct);
        // The target is our Payment id, never the Stripe session id.
        auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
            now, command.RequesterId, AuditActorRole.Member, AuditAction.PromotionCheckoutStarted,
            AuditTargetType.Payment, payment.Value.Id.ToString(), PaymentAudit.Details(payment.Value))));
        await unitOfWork.CommitAsync(ct);

        return session;
    }
}
