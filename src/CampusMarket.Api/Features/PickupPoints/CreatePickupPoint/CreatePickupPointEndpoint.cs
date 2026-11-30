using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;

public static class CreatePickupPointEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/", Handle)
            .WithName("CreatePickupPoint")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<Created<CreatePickupPointResponse>, BadRequest<Error>, Conflict<Error>>> Handle(
        CreatePickupPointRequest request,
        ClaimsPrincipal user,
        ICommandHandler<CreatePickupPointCommand, CreatePickupPointResponse> handler,
        CancellationToken ct)
    {
        var command = new CreatePickupPointCommand(
            request.Name, request.Kind, request.Latitude, request.Longitude, request.IsActive,
            user.GetMemberId());

        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.Type switch
            {
                ErrorType.Conflict => TypedResults.Conflict(result.Error),
                _ => TypedResults.BadRequest(result.Error)
            };

        return TypedResults.Created($"/api/v1/pickup-points/{result.Value.Id}", result.Value);
    }
}
