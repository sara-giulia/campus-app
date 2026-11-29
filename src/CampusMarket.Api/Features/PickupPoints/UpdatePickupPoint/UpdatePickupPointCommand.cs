using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;

public sealed record UpdatePickupPointCommand(
    Guid Id,
    string? Name,
    PickupPointKind? Kind,
    double Latitude,
    double Longitude,
    bool? IsActive) : ICommand<Guid>;
