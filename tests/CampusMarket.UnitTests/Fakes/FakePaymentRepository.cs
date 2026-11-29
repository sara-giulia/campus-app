using CampusMarket.Api.Domain.Payments;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakePaymentRepository : IPaymentRepository
{
    public List<Payment> Items { get; } = [];

    public int AddCount { get; private set; }

    public Task<bool> AddAsync(Payment payment, CancellationToken ct = default)
    {
        if (Items.Any(p => p.Id == payment.Id))
            return Task.FromResult(false);

        Items.Add(payment);
        AddCount++;
        return Task.FromResult(true);
    }

    public Task<Payment?> GetBySessionIdAsync(string sessionId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(p => p.SessionId == sessionId));

    public Task<IReadOnlyList<Payment>> GetAllAsync(CancellationToken ct = default)
    {
        IReadOnlyList<Payment> snapshot = Items
            .OrderByDescending(p => p.CreatedAt)
            .ToList();
        return Task.FromResult(snapshot);
    }
}
