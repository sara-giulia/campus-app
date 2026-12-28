using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Listings.ConfirmPickup;

public static class ConfirmPickupEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/pickup/confirm", HandleAsync)
            .WithName("ConfirmPickup")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<ConfirmPickupResponse>, ProblemHttpResult>> HandleAsync(
        ConfirmPickupRequest request,
        ClaimsPrincipal user,
        ICommandHandler<ConfirmPickupCommand, ConfirmPickupResponse> handler,
        IOutputCacheStore cache,
        CancellationToken ct)
    {
        var caller = user.AsCurrentMember();
        var command = new ConfirmPickupCommand(request.Token, caller.MemberId);

        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        await ListingsCache.ClearAsync(cache, ct);

        return TypedResults.Ok(result.Value);
    }
}
