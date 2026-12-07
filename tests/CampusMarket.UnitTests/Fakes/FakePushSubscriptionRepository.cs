using CampusMarket.Api.Domain.Push;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakePushSubscriptionRepository : IPushSubscriptionRepository
{
    public List<PushSubscription> Items { get; } = new();

    public void Add(PushSubscription subscription) => Items.Add(subscription);

    public Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(s => s.Endpoint == endpoint));

    public Task<IReadOnlyList<PushSubscription>> GetByMemberAsync(Guid memberId, int limit, CancellationToken ct = default)
    {
        IReadOnlyList<PushSubscription> found = Items
            .Where(s => s.MemberId == memberId)
            .OrderByDescending(s => s.CreatedAt)
            .Take(limit)
            .ToList();
        return Task.FromResult(found);
    }

    public void Delete(PushSubscription subscription) => Items.Remove(subscription);
}
