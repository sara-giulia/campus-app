using CampusMarket.Api.Features.Push.GetPushPublicKey;
using CampusMarket.Api.Features.Push.SendTestPush;
using CampusMarket.Api.Features.Push.SubscribePush;
using CampusMarket.Api.Features.Push.UnsubscribePush;

namespace CampusMarket.Api.Features.Push;

public static class PushEndpoints
{
    // GET /push/public-key, POST and DELETE /push/subscriptions, POST /push/test.
    public static IEndpointRouteBuilder MapPushEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/push");

        GetPushPublicKeyEndpoint.Map(group);
        SubscribePushEndpoint.Map(group);
        UnsubscribePushEndpoint.Map(group);
        SendTestPushEndpoint.Map(group);

        return app;
    }
}
