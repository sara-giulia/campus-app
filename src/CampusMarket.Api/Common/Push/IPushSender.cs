using CampusMarket.Api.Domain.Push;

namespace CampusMarket.Api.Common.Push;

public interface IPushSender
{
    /// <summary>
    /// The VAPID public key browsers subscribe with, or null when push is not configured.
    /// </summary>
    string? PublicKey { get; }

    /// <summary>
    /// Sends one notification. A refusal of the push service is a result, not an exception.
    /// </summary>
    Task<PushSendResult> SendAsync(PushSubscription subscription, PushPayload payload, CancellationToken ct);
}
