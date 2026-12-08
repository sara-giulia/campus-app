using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Push.SendTestPush;

public static class SendTestPushEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/test", Handle)
            .WithName("SendTestPush")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<PushDelivery>, JsonHttpResult<Error>>> Handle(
        ClaimsPrincipal user,
        ICommandHandler<SendTestPushCommand, PushDelivery> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new SendTestPushCommand(user.GetMemberId()), ct);

        if (result.IsFailure)
            return TypedResults.Json(result.Error, statusCode: StatusCodes.Status503ServiceUnavailable);

        return TypedResults.Ok(result.Value);
    }
}
