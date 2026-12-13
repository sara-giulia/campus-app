using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Push.SendTestPush;

public static class SendTestPushEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/test", HandleAsync)
            .WithName("SendTestPush")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<PushDelivery>, ProblemHttpResult>> HandleAsync(
        ClaimsPrincipal user,
        ICommandHandler<SendTestPushCommand, PushDelivery> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new SendTestPushCommand(user.GetMemberId()), ct);

        if (result.IsFailure)
            // Push.NotConfigured is Error.Unavailable, so ToProblem maps it to 503.
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
