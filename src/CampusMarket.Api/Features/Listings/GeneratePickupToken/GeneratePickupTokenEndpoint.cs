using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GeneratePickupToken;

public static class GeneratePickupTokenEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/reservations/{reservationId:guid}/pickup-token", HandleAsync)
            .WithName("GeneratePickupToken")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<GeneratePickupTokenResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        Guid reservationId,
        ClaimsPrincipal user,
        ICommandHandler<GeneratePickupTokenCommand, GeneratePickupTokenResponse> handler,
        CancellationToken ct)
    {
        var caller = user.AsCurrentMember();
        var command = new GeneratePickupTokenCommand(id, reservationId, caller.MemberId, caller.IsAdmin);

        var result = await handler.HandleAsync(command, ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
