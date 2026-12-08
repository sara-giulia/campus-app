using CampusMarket.Api.Domain.Push;
using CampusMarket.Api.Features.Push;

namespace CampusMarket.UnitTests.Fakes;

// A PushNotifier over fakes, shared by every test of a handler that sends push notifications.
public sealed class PushContext
{
    public static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    public FakePushSender Sender { get; } = new();
    public FakePushSubscriptionRepository Subscriptions { get; } = new();
    public FakeUnitOfWork UnitOfWork { get; } = new();
    public FakeLogger<PushNotifier> Logger { get; } = new();
    public PushNotifier Notifier { get; }

    public PushContext() => Notifier = new PushNotifier(Sender, Subscriptions, UnitOfWork, Logger);

    public PushSubscription Subscribe(Guid memberId, string name = "browser", DateTimeOffset? createdAt = null)
    {
        var subscription = PushSubscription.Create(
            memberId, $"https://push.example.com/{name}", "p256dh-key", "auth-key", createdAt ?? Now).Value;
        Subscriptions.Add(subscription);
        return subscription;
    }
}
