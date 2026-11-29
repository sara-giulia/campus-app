using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;

/// <summary>
/// The JSON body of PUT /api/v1/pickup-points/{id}. Kind and IsActive are nullable so a missing
/// one reaches the handler as null and becomes a 400 instead of silently taking a default.
/// </summary>
public sealed record UpdatePickupPointRequest(
    string? Name,
    PickupPointKind? Kind,
    double Latitude,
    double Longitude,
    bool? IsActive);
