using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;

// Only Admins reach this command (the endpoint needs the "Admin" policy). AdminId comes from the token.
public sealed record UpdatePickupPointCommand(
    Guid Id,
    string? Name,
    PickupPointKind? Kind,
    double Latitude,
    double Longitude,
    bool? IsActive,
    Guid AdminId) : ICommand<Guid>;
