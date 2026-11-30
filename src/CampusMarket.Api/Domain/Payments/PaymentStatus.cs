namespace CampusMarket.Api.Domain.Payments;

// A paid promotion goes through Pending (Stripe Checkout session created, no money charged yet) to
// Succeeded (the webhook received checkout.session.completed with a paid status). Failed is reserved
// for payments the webhook marks as unpaid; the row is kept so admins see every attempt.
public enum PaymentStatus
{
    Pending,
    Succeeded,
    Failed
}
