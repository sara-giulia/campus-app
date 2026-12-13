using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Features.Listings;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Moderation.LiftSuspension;

public static class LiftSuspensionEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{memberId:guid}/lift-suspension", HandleAsync)
            .WithName("LiftSuspension")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid memberId,
        ClaimsPrincipal user,
        ICommandHandler<LiftSuspensionCommand, Guid> handler,
        IOutputCacheStore cache,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new LiftSuspensionCommand(memberId, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        // The member's listings come back in the search at once.
        await ListingsCache.ClearAsync(cache, ct);

        return TypedResults.NoContent();
    }
}
