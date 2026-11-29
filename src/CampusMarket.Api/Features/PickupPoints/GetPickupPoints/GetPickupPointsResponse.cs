using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.GetPickupPoints;

public sealed record GetPickupPointsResponse(IReadOnlyList<GetPickupPointsItem> Items, int Count);

public sealed record GetPickupPointsItem(
    Guid Id,
    string Name,
    PickupPointKind Kind,
    double Latitude,
    double Longitude,
    bool IsActive)
{
    public static GetPickupPointsItem From(PickupPoint point) => new(
        point.Id,
        point.Name,
        point.Kind,
        point.Latitude,
        point.Longitude,
        point.IsActive);
}
