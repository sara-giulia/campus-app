using System.Globalization;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Payments;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.Payments.StripeWebhook;

// Receives one Stripe webhook event (checkout.session.completed). The signature is verified by the
// IStripeWebhookVerifier, so an attacker who guesses the URL cannot promote a listing: a bad
// signature answers 400 and nothing is saved. When Stripe says the session is paid, the matching
// Payment row goes from Pending to Succeeded and the listing is promoted until (now + PromotionDays).
// The flow is idempotent: Payment.MarkSucceeded refuses a second call, so a replayed webhook never
// double-promotes. The returned int is 1 when the listing was promoted, 0 when the event was
// ignored (replay, unpaid, wrong event type) so the endpoint can log it.
public sealed class StripeWebhookHandler(
    IStripeWebhookVerifier verifier,
    IPaymentRepository payments,
    IListingRepository listings,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IOptions<StripeOptions> stripeOptions)
    : ICommandHandler<StripeWebhookCommand, int>
{
    private const string CheckoutSessionCompleted = "checkout.session.completed";

    public async Task<Result<int>> HandleAsync(StripeWebhookCommand command, CancellationToken ct)
    {
        var verified = verifier.Verify(command.Payload, command.SignatureHeader);
        if (verified.IsFailure)
            return Result<int>.Failure(verified.Error);

        var evt = verified.Value;

        // Only the one event type the paid flow cares about is handled; anything else is a quiet
        // "ignored" so Stripe does not keep retrying a legitimate event the API does not use yet.
        if (evt.EventType != CheckoutSessionCompleted)
            return 0;

        var payment = await payments.GetBySessionIdAsync(evt.SessionId, ct);
        if (payment is null)
            return Result<int>.Failure(
                Error.NotFound("Payment.NotFound", $"Payment for session '{evt.SessionId}' was not found."));

        var now = timeProvider.GetUtcNow();

        if (!evt.IsPaid)
        {
            // Stripe reports an unpaid outcome: the row is kept so admins see the attempt, no
            // promotion is applied. Idempotent, like MarkSucceeded.
            // Only the first time is recorded: a replayed "unpaid" event changes nothing.
            if (payment.MarkFailed(now))
                AddEntry(now, AuditAction.PaymentFailed, payment);
            await unitOfWork.CommitAsync(ct);
            return 0;
        }

        if (!payment.MarkSucceeded(now))
            // The webhook was replayed after the payment was already marked. Idempotent: nothing
            // is saved, no second promotion is applied.
            return 0;

        var listing = await listings.GetByIdAsync(payment.ListingId, ct);
        if (listing is null)
        {
            // The listing was deleted between the Checkout page and the webhook. The Succeeded
            // payment row is still saved so admins see that money was taken; no promotion is applied.
            await unitOfWork.CommitAsync(ct);
            return Result<int>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{payment.ListingId}' was not found."));
        }

        var promotedUntil = now.AddDays(stripeOptions.Value.PromotionDays);
        var promoted = listing.Promote(promotedUntil);
        if (promoted.IsFailure)
        {
            // The listing is no longer Active (sold, expired, hidden). The payment stays Succeeded;
            // admins can refund it from the Stripe dashboard. The commit still saves the Succeeded
            // payment so admins see it.
            AddEntry(now, AuditAction.PaymentSucceededPromotionNotApplied, payment, $"reason={promoted.Error.Code}");
            await unitOfWork.CommitAsync(ct);
            return Result<int>.Failure(promoted.Error);
        }

        listings.Update(listing);
        AddEntry(now, AuditAction.PaymentSucceeded, payment,
            $"promotedUntil={promotedUntil.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)}");
        await unitOfWork.CommitAsync(ct);
        return 1;
    }

    // The webhook has no signed-in user: the actor is the System.
    private void AddEntry(DateTimeOffset now, AuditAction action, Payment payment, string? extra = null) =>
        auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
            now, null, AuditActorRole.System, action,
            AuditTargetType.Payment, payment.Id.ToString(), PaymentAudit.Details(payment, extra))));
}
