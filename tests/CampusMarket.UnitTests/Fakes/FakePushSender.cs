using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Push;

namespace CampusMarket.UnitTests.Fakes;

// Also compiled into the integration tests (linked file), so both use the same fake.
public sealed class FakePushSender : IPushSender
{
    // Null = push is not configured.
    public string? PublicKey { get; set; } = "test-public-key";

    // The answer for every subscription, unless its endpoint has one of its own.
    public PushSendResult Result { get; set; } = PushSendResult.Sent;

    public Dictionary<string, PushSendResult> ResultByEndpoint { get; } = new();

    public Exception? Throw { get; set; }

    public List<(Guid MemberId, string Endpoint, PushPayload Payload)> Sent { get; } = new();

    public Task<PushSendResult> SendAsync(PushSubscription subscription, PushPayload payload, CancellationToken ct)
    {
        Sent.Add((subscription.MemberId, subscription.Endpoint, payload));
        if (Throw is not null)
            throw Throw;

        return Task.FromResult(ResultByEndpoint.GetValueOrDefault(subscription.Endpoint, Result));
    }
}
