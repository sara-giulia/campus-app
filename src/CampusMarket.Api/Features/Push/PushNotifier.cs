using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Push;

namespace CampusMarket.Api.Features.Push;

public sealed record PushDelivery(int Sent, int Removed);

// Sends a notification to every browser of a member and deletes the subscriptions the push service no longer
// knows. It never throws: push is an extra, the action that triggered it has already succeeded.
// It commits the unit of work, so a handler calls it only after its own commit.
public sealed class PushNotifier(
    IPushSender sender,
    IPushSubscriptionRepository subscriptions,
    IUnitOfWork unitOfWork,
    ILogger<PushNotifier> logger)
{
    // Bounds the work of one send; a member rarely has more than a few browsers.
    public const int MaxSubscriptions = 10;

    // The server does not know the recipient's language, so the text is in Romanian, the app's default.
    // The message itself is not included: it would show on a locked screen.
    public Task NewMessageAsync(Guid recipientId, Guid conversationId, CancellationToken ct) =>
        SendAsync(recipientId, new PushPayload("Mesaj nou", "Ai primit un mesaj pe CampusMarket.", $"/messages/{conversationId}"), ct);

    public async Task<PushDelivery> SendAsync(Guid memberId, PushPayload payload, CancellationToken ct)
    {
        var sent = 0;
        var removed = 0;
        try
        {
            if (sender.PublicKey is null)
                return new PushDelivery(0, 0);

            var targets = await subscriptions.GetByMemberAsync(memberId, MaxSubscriptions, ct);
            // In parallel, so one slow push service does not add to the others.
            var results = await Task.WhenAll(targets.Select(target => sender.SendAsync(target, payload, ct)));
            sent = results.Count(result => result == PushSendResult.Sent);

            var gone = targets.Where((_, i) => results[i] == PushSendResult.Gone).ToList();
            if (gone.Count > 0)
            {
                gone.ForEach(subscriptions.Delete);
                await unitOfWork.CommitAsync(ct);
                removed = gone.Count;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Push notifications for member {MemberId} failed.", memberId);
        }

        return new PushDelivery(sent, removed);
    }
}
