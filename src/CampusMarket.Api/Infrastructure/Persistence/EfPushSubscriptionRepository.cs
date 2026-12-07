using CampusMarket.Api.Domain.Push;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfPushSubscriptionRepository(CampusMarketDbContext db) : IPushSubscriptionRepository
{
    public void Add(PushSubscription subscription) => db.PushSubscriptions.Add(subscription);

    public Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct = default) =>
        db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == endpoint, ct);

    public async Task<IReadOnlyList<PushSubscription>> GetByMemberAsync(Guid memberId, int limit, CancellationToken ct = default) =>
        await db.PushSubscriptions
            .Where(s => s.MemberId == memberId)
            .OrderByDescending(s => s.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);

    public void Delete(PushSubscription subscription) => db.PushSubscriptions.Remove(subscription);
}
