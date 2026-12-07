using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Push;

namespace CampusMarket.Api.Features.Push.SubscribePush;

// Upsert by endpoint: subscribing the same browser again updates its row and gives it to the caller.
public sealed class SubscribePushHandler(
    IPushSubscriptionRepository subscriptions,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<SubscribePushCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SubscribePushCommand command, CancellationToken ct)
    {
        var created = PushSubscription.Create(
            command.MemberId, command.Endpoint, command.P256dh, command.Auth, timeProvider.GetUtcNow());
        if (created.IsFailure)
            return Result<Guid>.Failure(created.Error);

        var subscription = await subscriptions.GetByEndpointAsync(created.Value.Endpoint, ct);
        if (subscription is null)
        {
            subscription = created.Value;
            subscriptions.Add(subscription);
        }
        else
        {
            subscription.Renew(created.Value);
        }

        await unitOfWork.CommitAsync(ct);

        return subscription.Id;
    }
}
