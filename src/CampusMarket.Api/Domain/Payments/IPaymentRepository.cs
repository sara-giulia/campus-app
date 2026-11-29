namespace CampusMarket.Api.Domain.Payments;

public interface IPaymentRepository
{
    /// <summary>
    /// Adds a payment. Returns false if a payment with the same Id already exists
    /// (nothing is added).
    /// </summary>
    Task<bool> AddAsync(Payment payment, CancellationToken ct = default);

    /// <summary>
    /// Returns the payment with that Stripe Checkout session id, or null when no such
    /// payment exists (the webhook answers 404). Tracked, so the webhook handler can
    /// change its status and the next CommitAsync persists it.
    /// </summary>
    Task<Payment?> GetBySessionIdAsync(string sessionId, CancellationToken ct = default);

    /// <summary>
    /// Returns every payment, newest first. Used by the admin page.
    /// </summary>
    Task<IReadOnlyList<Payment>> GetAllAsync(CancellationToken ct = default);
}
