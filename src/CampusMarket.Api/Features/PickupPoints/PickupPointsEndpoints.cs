using CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;
using CampusMarket.Api.Features.PickupPoints.GetPickupPoints;
using CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;

namespace CampusMarket.Api.Features.PickupPoints;

public static class PickupPointsEndpoints
{
    public static IEndpointRouteBuilder MapPickupPointsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/pickup-points");   // => /api/v1/pickup-points

        GetPickupPointsEndpoint.Map(group);
        CreatePickupPointEndpoint.Map(group);
        UpdatePickupPointEndpoint.Map(group);

        return app;
    }
}
