using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Push.SubscribePush;

public static class SubscribePushEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/subscriptions", HandleAsync)
            .WithName("SubscribePush")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        SubscribePushRequest request,
        ClaimsPrincipal user,
        ICommandHandler<SubscribePushCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new SubscribePushCommand(user.GetMemberId(), request.Endpoint, request.P256dh, request.Auth), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}
