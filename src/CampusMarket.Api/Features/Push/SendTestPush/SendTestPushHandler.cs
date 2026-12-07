using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Features.Push.SendTestPush;

// A test notification to the caller's own browsers; with none it answers 0 sent.
public sealed class SendTestPushHandler(IPushSender sender, PushNotifier notifier)
    : ICommandHandler<SendTestPushCommand, PushDelivery>
{
    public async Task<Result<PushDelivery>> HandleAsync(SendTestPushCommand command, CancellationToken ct)
    {
        if (sender.PublicKey is null)
            return Result<PushDelivery>.Failure(PushErrors.NotConfigured());

        return await notifier.SendAsync(
            command.MemberId, new PushPayload("CampusMarket", "Notificările funcționează.", "/profile"), ct);
    }
}
