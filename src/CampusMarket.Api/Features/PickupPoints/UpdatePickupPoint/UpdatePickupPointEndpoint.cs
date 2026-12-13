using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;

public static class UpdatePickupPointEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}", HandleAsync)
            .WithName("UpdatePickupPoint")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id,
        UpdatePickupPointRequest request,
        ClaimsPrincipal user,
        ICommandHandler<UpdatePickupPointCommand, Guid> handler,
        CancellationToken ct)
    {
        var command = new UpdatePickupPointCommand(
            id, request.Name, request.Kind, request.Latitude, request.Longitude, request.IsActive,
            user.GetMemberId());

        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}
