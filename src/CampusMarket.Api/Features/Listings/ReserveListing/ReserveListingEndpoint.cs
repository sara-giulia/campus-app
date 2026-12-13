using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Listings.ReserveListing;

public static class ReserveListingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/reservations", HandleAsync)
            .WithName("ReserveListing")
            .RequireAuthorization();
    }

    private static async Task<Results<CreatedAtRoute<ReserveListingResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        ICommandHandler<ReserveListingCommand, ReserveListingResponse> handler,
        IOutputCacheStore cache,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new ReserveListingCommand(id, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        await ListingsCache.ClearAsync(cache, ct);

        // Location points to the buyer's reservations, where the new one is listed.
        return TypedResults.CreatedAtRoute(result.Value, "GetMyReservations");
    }
}
