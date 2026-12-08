using System.Net;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.Push;

// One browser that accepted Web Push notifications. The endpoint (a URL of the browser's push service)
// identifies it: one row per endpoint, owned by the member who subscribed last on that browser.
public sealed class PushSubscription
{
    public const int MaxEndpointLength = 2048;
    public const int MaxKeyLength = 256;

    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    public string Endpoint { get; private set; } = string.Empty;
    public string P256dh { get; private set; } = string.Empty;
    public string Auth { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    private PushSubscription() { }

    public static Result<PushSubscription> Create(
        Guid memberId, string? endpoint, string? p256dh, string? auth, DateTimeOffset createdAt)
    {
        if (!IsPushServiceUrl(endpoint))
            return Result<PushSubscription>.Failure(
                Error.Validation("Push.InvalidEndpoint", "The endpoint must be the https address of a push service."));

        if (!IsKey(p256dh) || !IsKey(auth))
            return Result<PushSubscription>.Failure(
                Error.Validation("Push.InvalidKeys", "The p256dh and auth keys must be base64url texts."));

        return new PushSubscription
        {
            Id = Guid.NewGuid(),
            MemberId = memberId,
            Endpoint = endpoint!,
            P256dh = p256dh!,
            Auth = auth!,
            CreatedAt = createdAt
        };
    }

    // The same browser subscribed again, maybe after another member logged in on it.
    public void Renew(PushSubscription latest)
    {
        MemberId = latest.MemberId;
        P256dh = latest.P256dh;
        Auth = latest.Auth;
    }

    // The server sends requests to this address, so it must not point at the server itself or its network:
    // only https and a host name (no IP address, no single-label name such as "localhost" or "db").
    private static bool IsPushServiceUrl(string? endpoint) =>
        endpoint is { Length: <= MaxEndpointLength }
        && Uri.TryCreate(endpoint, UriKind.Absolute, out var url)
        && url.Scheme == Uri.UriSchemeHttps
        && !IPAddress.TryParse(url.DnsSafeHost, out _)
        && url.Host.TrimEnd('.').Contains('.');

    private static bool IsKey(string? key) =>
        key is { Length: > 0 and <= MaxKeyLength }
        && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '=');
}
