using CampusMarket.Api.Domain.Push;

namespace CampusMarket.Api.Common.Push;

// What the service worker shows (frontend/public/sw.js); Url is a path of the web app.
public sealed record PushPayload(string Title, string Body, string Url);

public enum PushSendResult
{
    Sent,
    // The push service answered 404 or 410: the subscription will never work again.
    Gone,
    Failed
}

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
