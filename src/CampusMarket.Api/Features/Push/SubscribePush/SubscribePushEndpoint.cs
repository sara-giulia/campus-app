using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Push.SubscribePush;

public static class SubscribePushEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/subscriptions", Handle)
            .WithName("SubscribePush")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, BadRequest<Error>>> Handle(
        SubscribePushRequest request,
        ClaimsPrincipal user,
        ICommandHandler<SubscribePushCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new SubscribePushCommand(user.GetMemberId(), request.Endpoint, request.P256dh, request.Auth), ct);

        if (result.IsFailure)
            return TypedResults.BadRequest(result.Error);

        return TypedResults.NoContent();
    }
}
