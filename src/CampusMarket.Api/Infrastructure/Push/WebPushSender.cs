using System.Net;
using System.Text.Json;
using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Push;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Options;
using LibraryPushSubscription = Lib.Net.Http.WebPush.PushSubscription;
using PushSubscription = CampusMarket.Api.Domain.Push.PushSubscription;

namespace CampusMarket.Api.Infrastructure.Push;

// IPushSender over Lib.Net.Http.WebPush (payload encryption and the VAPID header).
// The endpoint and the keys of a subscription are never logged: they allow sending to that browser.
public sealed partial class WebPushSender(HttpClient http, IOptions<PushOptions> options, ILogger<WebPushSender> logger) : IPushSender
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly PushOptions _options = options.Value;

    public string? PublicKey => _options.IsConfigured ? _options.VapidPublicKey : null;

    public async Task<PushSendResult> SendAsync(PushSubscription subscription, PushPayload payload, CancellationToken ct)
    {
        if (!_options.IsConfigured)
            return PushSendResult.Failed;

        try
        {
            var target = new LibraryPushSubscription { Endpoint = subscription.Endpoint };
            target.SetKey(PushEncryptionKeyName.P256DH, subscription.P256dh);
            target.SetKey(PushEncryptionKeyName.Auth, subscription.Auth);

            using var authentication = new VapidAuthentication(_options.VapidPublicKey, _options.VapidPrivateKey)
            {
                Subject = _options.VapidSubject
            };
            var message = new PushMessage(JsonSerializer.Serialize(payload, Json));

            await new PushServiceClient(http).RequestPushMessageDeliveryAsync(target, message, authentication, ct);
            return PushSendResult.Sent;
        }
        catch (PushServiceClientException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return PushSendResult.Gone;
        }
        // A cancelled ct (the request aborted, the app stopping) is not a failed push: it propagates.
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Wrong keys, a refused or unreachable push service, a timeout.
            // Only the type: the message can contain the subscription endpoint (a secret URL).
            LogNotSent(logger, ex.GetType().Name);
            return PushSendResult.Failed;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A push notification was not sent ({Error})")]
    private static partial void LogNotSent(ILogger logger, string error);
}
