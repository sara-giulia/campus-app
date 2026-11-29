using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;

public sealed record CreatePickupPointCommand(
    string? Name,
    PickupPointKind? Kind,
    double Latitude,
    double Longitude,
    bool IsActive) : ICommand<CreatePickupPointResponse>;
