using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;

/// <summary>
/// The JSON body of POST /api/v1/pickup-points. Only an Admin calls this endpoint.
/// Kind is nullable so that a missing field reaches the handler as null and becomes a 400
/// (PickupPoint.KindRequired), rather than silently defaulting to the first enum value.
/// </summary>
public sealed record CreatePickupPointRequest(
    string? Name,
    PickupPointKind? Kind,
    double Latitude,
    double Longitude,
    bool IsActive = true);
