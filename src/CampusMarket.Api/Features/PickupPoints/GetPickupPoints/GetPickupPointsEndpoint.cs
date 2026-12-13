using System.Security.Claims;
using CampusMarket.Api.Common.CQRS;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.PickupPoints.GetPickupPoints;

public static class GetPickupPointsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        // Public: the listing form, the browse filter and the listing map all need the list
        // without a token. Admins see the deactivated points too by passing ?includeInactive=true.
        group.MapGet("/", HandleAsync)
            .WithName("GetPickupPoints");
    }

    private static async Task<Ok<GetPickupPointsResponse>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<GetPickupPointsQuery, GetPickupPointsResponse> handler,
        CancellationToken ct,
        bool includeInactive = false)
    {
        // Only an Admin may ask for the deactivated points; everyone else gets the active ones.
        var canSeeInactive = includeInactive && user.IsInRole("Admin");

        var result = await handler.HandleAsync(new GetPickupPointsQuery(canSeeInactive), ct);

        return TypedResults.Ok(result.Value);
    }
}
