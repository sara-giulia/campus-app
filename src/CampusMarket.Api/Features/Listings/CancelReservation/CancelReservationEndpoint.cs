using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Listings.CancelReservation;

public static class CancelReservationEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}/reservations/{reservationId:guid}", HandleAsync)
            .WithName("CancelReservation")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id,
        Guid reservationId,
        ClaimsPrincipal user,
        ICommandHandler<CancelReservationCommand, Guid> handler,
        IOutputCacheStore cache,
        CancellationToken ct)
    {
        var caller = user.AsCurrentMember();
        var command = new CancelReservationCommand(id, reservationId, caller.MemberId, caller.IsAdmin);

        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        await ListingsCache.ClearAsync(cache, ct);

        return TypedResults.NoContent();
    }
}
