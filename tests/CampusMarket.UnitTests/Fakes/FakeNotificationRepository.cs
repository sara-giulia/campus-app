using CampusMarket.Api.Domain.Notifications;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeNotificationRepository : INotificationRepository
{
    public List<Notification> Items { get; } = new();

    public void Add(Notification notification) => Items.Add(notification);

    public Task<Notification?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(n => n.Id == id));

    public Task<List<Notification>> GetByMemberAsync(Guid memberId, CancellationToken ct = default) =>
        Task.FromResult(Items
            .Where(n => n.MemberId == memberId)
            .OrderByDescending(n => n.CreatedAt)
            .ToList());

    public Task<List<Notification>> GetUnreadForMemberAsync(Guid memberId, CancellationToken ct = default) =>
        Task.FromResult(Items.Where(n => n.MemberId == memberId && !n.IsRead).ToList());

    public Task<int> CountUnreadAsync(Guid memberId, CancellationToken ct = default) =>
        Task.FromResult(Items.Count(n => n.MemberId == memberId && !n.IsRead));

    // Like EfNotificationRepository: one type, created at or after since, with a listing, newest first, each listing once.
    public Task<IReadOnlyList<Guid>> GetListingIdsAsync(
        Guid memberId, NotificationType type, DateTimeOffset since, CancellationToken ct = default)
    {
        IReadOnlyList<Guid> listingIds = Items
            .Where(n => n.MemberId == memberId && n.Type == type && n.CreatedAt >= since && n.ListingId != null)
            .OrderByDescending(n => n.CreatedAt)
            .ThenBy(n => n.Id)
            .Select(n => n.ListingId!.Value)
            .Distinct()
            .ToList();
        return Task.FromResult(listingIds);
    }
}
