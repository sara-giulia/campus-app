using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Push;

namespace CampusMarket.Api.Features.Push.UnsubscribePush;

// Idempotent. Only the caller's own subscription is deleted; the value says whether one was.
public sealed class UnsubscribePushHandler(IPushSubscriptionRepository subscriptions, IUnitOfWork unitOfWork)
    : ICommandHandler<UnsubscribePushCommand, bool>
{
    public async Task<Result<bool>> HandleAsync(UnsubscribePushCommand command, CancellationToken ct)
    {
        var subscription = await subscriptions.GetByEndpointAsync(command.Endpoint ?? string.Empty, ct);
        if (subscription is null || subscription.MemberId != command.MemberId)
            return false;

        subscriptions.Delete(subscription);
        await unitOfWork.CommitAsync(ct);

        return true;
    }
}
