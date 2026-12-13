using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarket.Api.Features.Push.UnsubscribePush;

public static class UnsubscribePushEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/subscriptions", HandleAsync)
            .WithName("UnsubscribePush")
            .RequireAuthorization();
    }

    private static async Task<NoContent> HandleAsync(
        [FromBody] UnsubscribePushRequest request,
        ClaimsPrincipal user,
        ICommandHandler<UnsubscribePushCommand, bool> handler,
        CancellationToken ct)
    {
        await handler.HandleAsync(new UnsubscribePushCommand(user.GetMemberId(), request.Endpoint), ct);

        return TypedResults.NoContent();
    }
}
