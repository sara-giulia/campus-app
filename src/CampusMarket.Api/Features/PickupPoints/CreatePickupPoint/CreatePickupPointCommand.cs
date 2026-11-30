using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;

// Only Admins reach this command (the endpoint needs the "Admin" policy). AdminId comes from the token.
public sealed record CreatePickupPointCommand(
    string? Name,
    PickupPointKind? Kind,
    double Latitude,
    double Longitude,
    bool IsActive,
    Guid AdminId) : ICommand<CreatePickupPointResponse>;
