using CampusMarket.Api.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfPaymentRepository(CampusMarketDbContext db) : IPaymentRepository
{
    public async Task<bool> AddAsync(Payment payment, CancellationToken ct = default)
    {
        if (await db.Payments.AnyAsync(p => p.Id == payment.Id, ct))
            return false;

        db.Payments.Add(payment);
        return true;
    }

    // Tracked on purpose: the webhook handler flips the status and the next CommitAsync saves it.
    public Task<Payment?> GetBySessionIdAsync(string sessionId, CancellationToken ct = default) =>
        db.Payments.FirstOrDefaultAsync(p => p.SessionId == sessionId, ct);

    public async Task<IReadOnlyList<Payment>> GetAllAsync(CancellationToken ct = default) =>
        await db.Payments
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);
}
