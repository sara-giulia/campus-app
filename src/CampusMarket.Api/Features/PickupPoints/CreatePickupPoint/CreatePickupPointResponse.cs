using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;

public sealed record CreatePickupPointResponse(
    Guid Id,
    string Name,
    PickupPointKind Kind,
    double Latitude,
    double Longitude,
    bool IsActive)
{
    public static CreatePickupPointResponse From(PickupPoint point) => new(
        point.Id,
        point.Name,
        point.Kind,
        point.Latitude,
        point.Longitude,
        point.IsActive);
}
