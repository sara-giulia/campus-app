namespace CampusMarket.Api.Domain.Push;

public interface IPushSubscriptionRepository
{
    /// <summary>
    /// Adds a subscription. Saved by IUnitOfWork.CommitAsync.
    /// </summary>
    void Add(PushSubscription subscription);

    /// <summary>
    /// The subscription with this endpoint, tracked, or null.
    /// </summary>
    Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct = default);

    /// <summary>
    /// The newest subscriptions of the member (at most <paramref name="limit"/>), tracked.
    /// </summary>
    Task<IReadOnlyList<PushSubscription>> GetByMemberAsync(Guid memberId, int limit, CancellationToken ct = default);

    void Delete(PushSubscription subscription);
}
